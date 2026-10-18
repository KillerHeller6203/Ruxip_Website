using System.Text.Json;
using AiWindowsHelper.Server.Auth;
using AiWindowsHelper.Server.Billing;

namespace AiWindowsHelper.Server;

/// <summary>
/// What the website needs: who am I, delete me, buy Pro, Razorpay's webhook, the latest
/// download, and handing a sign-in to the desktop app.
/// </summary>
public static class AccountEndpoints
{
    public static void MapAccount(this WebApplication app)
    {
        app.MapGet("/v1/me", (HttpRequest req, TokenService tokens, UserStore users, OrderStore orders, ServerOptions o) =>
        {
            if (Me(req, tokens, users) is not { } user) return Error(401, "Sign in again.");
            users.TryConsumeQuota(user.Id, 0, 0, out var usedToday);
            var now = DateTimeOffset.UtcNow;
            return Results.Ok(new
            {
                email = user.Email,
                createdAt = user.CreatedAt,
                plan = user.IsPro(now) ? "pro" : "free",
                planUntil = user.IsPro(now) ? user.PlanUntil : null,
                usedToday,
                dailyLimit = user.IsPro(now) ? o.ProDailyTokenLimit : o.DailyTokenLimit,
                payments = orders.ForUser(user.Id).Take(12).Select(p => new { date = p.PaidAt, amount = p.AmountPaise / 100.0, period = p.Period, id = p.PaymentId }),
            });
        });

        app.MapDelete("/v1/me", (HttpRequest req, TokenService tokens, UserStore users, OrderStore orders) =>
        {
            if (Me(req, tokens, users) is not { } user) return Error(401, "Sign in again.");
            orders.ForgetUser(user.Id);
            users.Delete(user.Id);
            return Results.Ok(new { deleted = true });
        });

        app.MapGet("/v1/billing/config", (BillingOptions b) => Results.Ok(new
        {
            enabled = b.IsConfigured,
            keyId = b.KeyId,
            monthly = b.ProMonthlyPaise / 100.0,
            yearly = b.ProYearlyPaise / 100.0,
        }));

        app.MapPost("/v1/billing/order", async (HttpRequest req, TokenService tokens, UserStore users, BillingOptions b,
            Razorpay razorpay, OrderStore orders, RateLimiter limiter, CancellationToken ct) =>
        {
            if (Me(req, tokens, users) is not { } user) return Error(401, "Sign in again.");
            if (!b.IsConfigured) return Error(503, "Payments aren't switched on yet.");
            if (!limiter.Allow($"order:{user.Id}", 10, TimeSpan.FromMinutes(10))) return Error(429, "Too many attempts. Wait a few minutes.");

            var body = await ReadJsonAsync(req);
            var period = Str(body, "period") == "yearly" ? "yearly" : "monthly";
            var amount = razorpay.PriceFor(period);   // never from the client
            string orderId;
            try { orderId = await razorpay.CreateOrderAsync(amount, $"rx_{user.Id[..8]}_{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}", user.Id, period, ct); }
            catch (Exception ex) when (ex is HttpRequestException or InvalidOperationException or TaskCanceledException)
            {
                return Error(502, "Couldn't start the payment. Try again in a minute.");
            }
            orders.Add(new OrderRecord { OrderId = orderId, UserId = user.Id, Period = period, AmountPaise = amount, CreatedAt = DateTimeOffset.UtcNow });
            return Results.Ok(new { orderId, amount, currency = "INR", keyId = b.KeyId, email = user.Email });
        });

        // Checkout's success handler posts here. The webhook below is the backup if the
        // browser closes first; whichever arrives first extends the plan, the other does nothing.
        app.MapPost("/v1/billing/verify", async (HttpRequest req, TokenService tokens, UserStore users, Razorpay razorpay, OrderStore orders) =>
        {
            if (Me(req, tokens, users) is not { } user) return Error(401, "Sign in again.");
            var body = await ReadJsonAsync(req);
            var orderId = Str(body, "orderId") ?? "";
            var paymentId = Str(body, "paymentId") ?? "";
            var signature = Str(body, "signature") ?? "";
            var order = orders.Find(orderId);
            if (order is null || order.UserId != user.Id) return Error(404, "That payment isn't yours.");
            if (!razorpay.CheckoutSignatureValid(orderId, paymentId, signature)) return Error(400, "The payment couldn't be verified.");

            var updated = Pay(order, paymentId, users, orders) ?? users.FindById(user.Id)!;
            return Results.Ok(new { plan = "pro", planUntil = updated.PlanUntil });
        });

        app.MapPost("/v1/billing/webhook", async (HttpRequest req, Razorpay razorpay, OrderStore orders, UserStore users, ILogger<Program> log) =>
        {
            using var reader = new StreamReader(req.Body);
            var raw = await reader.ReadToEndAsync();
            if (!razorpay.WebhookSignatureValid(raw, req.Headers["X-Razorpay-Signature"].ToString())) return Results.StatusCode(400);

            try
            {
                using var doc = JsonDocument.Parse(raw);
                var ev = doc.RootElement.GetProperty("event").GetString();
                if (ev is "payment.captured" or "order.paid")
                {
                    var payment = doc.RootElement.GetProperty("payload").GetProperty("payment").GetProperty("entity");
                    var orderId = payment.GetProperty("order_id").GetString() ?? "";
                    var paymentId = payment.GetProperty("id").GetString() ?? "";
                    if (orders.Find(orderId) is { } order) Pay(order, paymentId, users, orders);
                }
            }
            catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException)
            {
                log.LogWarning("Webhook with an unexpected shape ignored.");
            }
            return Results.Ok();   // 2xx so Razorpay doesn't retry what we deliberately ignored
        });

        app.MapGet("/v1/downloads/latest", (IConfiguration config) => Results.Ok(new
        {
            version = config["Download:Version"] ?? "0.9.0",
            url = config["Download:Url"] ?? "",
            sha256 = config["Download:Sha256"] ?? "",
            notes = config["Download:Notes"] ?? "",
        }));

        // The website, after the user signed in there, asks for a one-time code for the desktop
        // app that's waiting on its loopback address. Only the website (shared secret) may ask.
        app.MapPost("/v1/auth/browser/approve", async (HttpRequest req, ServerOptions o, TokenService tokens, UserStore users, BrowserFlow flow) =>
        {
            if (o.WebsiteSecret.Length == 0 || req.Headers["X-Ruxip-Site"].ToString() != o.WebsiteSecret) return Error(403, "Not allowed.");
            if (Me(req, tokens, users) is not { } user) return Error(401, "Sign in again.");
            var body = await ReadJsonAsync(req);
            var redirectUri = Str(body, "redirect_uri");
            var state = Str(body, "state");
            if (!BrowserFlow.IsLoopbackRedirect(redirectUri) || string.IsNullOrWhiteSpace(state)) return Error(400, "That sign-in link is not valid.");
            var code = flow.IssueCode(user.Id, state!);
            var sep = redirectUri!.Contains('?') ? "&" : "?";
            return Results.Ok(new { redirect = $"{redirectUri}{sep}code={Uri.EscapeDataString(code)}&state={Uri.EscapeDataString(state!)}" });
        });
    }

    /// <summary>Marks the order paid and extends Pro, once. Returns the user when it did.</summary>
    public static UserRecord? Pay(OrderRecord order, string paymentId, UserStore users, OrderStore orders)
    {
        var now = DateTimeOffset.UtcNow;
        return orders.MarkPaid(order.OrderId, paymentId, now) ? users.ExtendPro(order.UserId, Razorpay.PeriodLength(order.Period), now) : null;
    }

    private static UserRecord? Me(HttpRequest req, TokenService tokens, UserStore users)
    {
        var header = req.Headers.Authorization.ToString();
        var token = header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? header[7..].Trim() : null;
        var id = tokens.Validate(token);
        var user = id is null ? null : users.FindById(id);
        return user is { Blocked: false } ? user : null;
    }

    private static IResult Error(int status, string message) => Results.Json(new { error = new { message } }, statusCode: status);

    private static async Task<JsonElement> ReadJsonAsync(HttpRequest req)
    {
        try { return await JsonSerializer.DeserializeAsync<JsonElement>(req.Body); }
        catch (JsonException) { return default; }
    }

    private static string? Str(JsonElement el, string name) =>
        el.ValueKind == JsonValueKind.Object && el.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
}
