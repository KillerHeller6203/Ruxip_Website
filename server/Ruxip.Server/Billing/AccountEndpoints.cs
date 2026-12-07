using System.Text.Json;
using Ruxip.Server.Auth;
using Ruxip.Server.Billing;
using static Ruxip.Server.Http;

namespace Ruxip.Server;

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
            var now = DateTimeOffset.UtcNow;
            var balance = CreditsView(users, user.Id, o, now);
            return Results.Ok(new
            {
                email = user.Email,
                createdAt = user.CreatedAt,
                plan = user.IsPro(now) ? "pro" : "free",
                planUntil = user.IsPro(now) ? user.PlanUntil : null,
                balance.dailyCredits,
                balance.dailyCreditsUsed,
                balance.credits,
                balance.creditsExpireAt,
                payments = orders.ForUser(user.Id).Take(12).Select(p => new { date = p.PaidAt, amount = p.AmountPaise / 100.0, period = p.Period, credits = p.Credits, id = p.PaymentId }),
                displayName = user.DisplayName,
                hasAvatar = user.Avatar is not null,
                profileUpdatedAt = user.ProfileUpdatedAt,
            });
        });

        // The name and picture, so they follow the account to every PC (the desktop app syncs them).
        app.MapPut("/v1/me/profile", async (HttpRequest req, TokenService tokens, UserStore users) =>
        {
            if (Me(req, tokens, users) is not { } user) return Error(401, "Sign in again.");
            if (req.ContentLength > Profile.MaxRequestBytes) return Error(413, "That picture is too big.");
            LimitBody(req, Profile.MaxRequestBytes);
            var body = await ReadJsonAsync(req);
            if (body.ValueKind != JsonValueKind.Object) return Error(400, "Send a name or a picture.");

            string? name = null, avatar = null;
            var setName = body.TryGetProperty("displayName", out _);
            var setAvatar = body.TryGetProperty("avatar", out _);
            if (setName && !Profile.TryName(Str(body, "displayName"), out name)) return Error(400, "Names can be up to 60 characters.");
            if (setAvatar && !Profile.TryPicture(Str(body, "avatar"), out avatar)) return Error(400, "The picture must be a PNG or JPEG under 96 KB.");
            if (!setName && !setAvatar) return Error(400, "Send a name or a picture.");

            var updated = users.UpdateProfile(user.Id, u =>
            {
                if (setName) u.DisplayName = name;
                if (setAvatar) u.Avatar = avatar;
            }, DateTimeOffset.UtcNow);
            return updated is null
                ? Error(401, "Sign in again.")
                : Results.Ok(new { displayName = updated.DisplayName, hasAvatar = updated.Avatar is not null, profileUpdatedAt = updated.ProfileUpdatedAt });
        });

        app.MapGet("/v1/me/avatar", (HttpRequest req, TokenService tokens, UserStore users) =>
        {
            if (Me(req, tokens, users) is not { } user) return Error(401, "Sign in again.");
            if (user.Avatar is null) return Error(404, "No picture.");
            var bytes = Convert.FromBase64String(user.Avatar);
            return Results.File(bytes, Profile.IsPng(bytes) ? "image/png" : "image/jpeg");
        });

        app.MapDelete("/v1/me", (HttpRequest req, TokenService tokens, UserStore users, OrderStore orders, Support.SupportStore support) =>
        {
            if (Me(req, tokens, users) is not { } user) return Error(401, "Sign in again.");
            orders.ForgetUser(user.Id);
            support.ForgetUser(user.Id);
            users.Delete(user.Id);
            return Results.Ok(new { deleted = true });
        });

        app.MapGet("/v1/billing/config", (BillingOptions b, ServerOptions o) => Results.Ok(new
        {
            enabled = b.IsConfigured,
            keyId = b.KeyId,
            monthly = b.ProMonthlyPaise / 100.0,
            yearly = b.ProYearlyPaise / 100.0,
            packs = b.EffectivePacks.Select(p => new { id = p.Id, credits = p.Credits, price = p.Paise / 100.0 }),
            dailyCredits = o.DailyCredits,
            proDailyCredits = o.ProDailyCredits,
        }));

        app.MapPost("/v1/billing/order", async (HttpRequest req, TokenService tokens, UserStore users, BillingOptions b,
            Razorpay razorpay, OrderStore orders, RateLimiter limiter, CancellationToken ct) =>
        {
            if (Me(req, tokens, users) is not { } user) return Error(401, "Sign in again.");
            if (!b.IsConfigured) return Error(503, "Payments aren't switched on yet.");
            if (user.IsTrial) return Error(403, "Sign in first: payments go to an account.");
            if (!limiter.Allow($"order:{user.Id}", 10, TimeSpan.FromMinutes(10))) return Error(429, "Too many attempts. Wait a few minutes.");

            var body = await ReadJsonAsync(req);
            // A credit pack ({"pack":"small"}) or Pro ({"period":"monthly"|"yearly"}). Prices and
            // credits come from this server's settings, never from the client.
            string period;
            int amount, credits = 0;
            if (Str(body, "pack") is { } packId)
            {
                if (b.EffectivePacks.FirstOrDefault(p => p.Id == packId) is not { } pack) return Error(400, "That credit pack doesn't exist.");
                (period, amount, credits) = (Razorpay.CreditsKind, pack.Paise, pack.Credits);
            }
            else
            {
                period = Str(body, "period") == "yearly" ? "yearly" : "monthly";
                amount = razorpay.PriceFor(period);
            }
            string orderId;
            try { orderId = await razorpay.CreateOrderAsync(amount, $"rx_{user.Id[..Math.Min(8, user.Id.Length)]}_{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}", user.Id, period, ct); }
            catch (Exception ex) when (ex is HttpRequestException or InvalidOperationException or TaskCanceledException)
            {
                return Error(502, "Couldn't start the payment. Try again in a minute.");
            }
            orders.Add(new OrderRecord { OrderId = orderId, UserId = user.Id, Period = period, Credits = credits, AmountPaise = amount, CreatedAt = DateTimeOffset.UtcNow });
            return Results.Ok(new { orderId, amount, currency = "INR", keyId = b.KeyId, email = user.Email });
        });

        // Checkout's success handler posts here. The webhook below is the backup if the
        // browser closes first; whichever arrives first extends the plan, the other does nothing.
        app.MapPost("/v1/billing/verify", async (HttpRequest req, TokenService tokens, UserStore users, Razorpay razorpay, OrderStore orders, Support.MetricsStore metrics) =>
        {
            if (Me(req, tokens, users) is not { } user) return Error(401, "Sign in again.");
            var body = await ReadJsonAsync(req);
            var orderId = Str(body, "orderId") ?? "";
            var paymentId = Str(body, "paymentId") ?? "";
            var signature = Str(body, "signature") ?? "";
            var order = orders.Find(orderId);
            if (order is null || order.UserId != user.Id) return Error(404, "That payment isn't yours.");
            if (!razorpay.CheckoutSignatureValid(orderId, paymentId, signature)) return Error(400, "The payment couldn't be verified.");

            var updated = Pay(order, paymentId, users, orders, metrics) ?? users.FindById(user.Id)!;
            var now = DateTimeOffset.UtcNow;
            return Results.Ok(new
            {
                plan = updated.IsPro(now) ? "pro" : "free",
                planUntil = updated.IsPro(now) ? updated.PlanUntil : null,
                credits = Credits.Show(updated.CreditsLeft(now)),
            });
        });

        app.MapPost("/v1/billing/webhook", async (HttpRequest req, Razorpay razorpay, OrderStore orders, UserStore users, Support.MetricsStore metrics, ILogger<Program> log) =>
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
                    if (orders.Find(orderId) is { } order) Pay(order, paymentId, users, orders, metrics);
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
            // Keep in step with the installer (build/installer.iss) and the website (NEXT_PUBLIC_APP_VERSION).
            version = config["Download:Version"] ?? "0.1.0",
            url = config["Download:Url"] ?? "",
            sha256 = config["Download:Sha256"] ?? "",
            notes = config["Download:Notes"] ?? "",
        }));

        // The website, after the user signed in there, asks for a one-time code for the desktop
        // app that's waiting on its loopback address. Only the website (shared secret) may ask.
        app.MapPost("/v1/auth/browser/approve", async (HttpRequest req, ServerOptions o, TokenService tokens, UserStore users, BrowserFlow flow) =>
        {
            if (!IsWebsite(req, o)) return Error(403, "Not allowed.");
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

    /// <summary>Marks the order paid and adds what was bought (Pro time or credits), once. Returns the user when it did.</summary>
    public static UserRecord? Pay(OrderRecord order, string paymentId, UserStore users, OrderStore orders, Support.MetricsStore? metrics = null)
    {
        var now = DateTimeOffset.UtcNow;
        if (!orders.MarkPaid(order.OrderId, paymentId, now)) return null;
        metrics?.Change(m =>
        {
            if (order.Period == Razorpay.CreditsKind) m.PackSales++; else m.ProSales++;
            m.RevenuePaise += order.AmountPaise;
        });
        return order.Period == Razorpay.CreditsKind
            ? users.AddCredits(order.UserId, (long)order.Credits * Credits.Milli, now)
            : users.ExtendPro(order.UserId, Razorpay.PeriodLength(order.Period), now);
    }

    /// <summary>Today's daily credits and bought credits, as the website and the app show them.</summary>
    public static (int dailyCredits, string dailyCreditsUsed, string credits, DateTimeOffset? creditsExpireAt) CreditsView(
        UserStore users, string userId, ServerOptions o, DateTimeOffset now)
    {
        var user = users.FindById(userId)!;
        var daily = Credits.DailyMilli(user, o);
        var used = user.QuotaDay == now.UtcDateTime.ToString("yyyy-MM-dd") ? Math.Min(user.UsedToday, daily) : 0;
        var left = user.CreditsLeft(now);
        return (daily / Credits.Milli, Credits.Show(used), Credits.Show(left), left > 0 ? user.CreditsExpireAt : null);
    }

    private static UserRecord? Me(HttpRequest req, TokenService tokens, UserStore users)
    {
        var header = req.Headers.Authorization.ToString();
        var token = header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? header[7..].Trim() : null;
        var id = tokens.Validate(token);
        var user = id is null ? null : users.FindById(id);
        return user is { Blocked: false } ? user : null;
    }
}
