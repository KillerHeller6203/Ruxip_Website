using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace AiWindowsHelper.Server.Billing;

public sealed class BillingOptions
{
    /// <summary>Razorpay key id (rzp_test_… or rzp_live_…). Empty = payments switched off.</summary>
    public string KeyId { get; set; } = "";
    public string KeySecret { get; set; } = "";
    /// <summary>Set in the Razorpay dashboard for the webhook; different from the key secret.</summary>
    public string WebhookSecret { get; set; } = "";

    /// <summary>Prices in paise (₹499.00 = 49900). The server is the only place prices are trusted.</summary>
    public int ProMonthlyPaise { get; set; } = 49_900;
    public int ProYearlyPaise { get; set; } = 499_000;

    public bool IsConfigured => KeyId.Length > 0 && KeySecret.Length > 0;
}

/// <summary>One checkout: created before payment, marked paid exactly once.</summary>
public sealed class OrderRecord
{
    public string OrderId { get; set; } = "";
    public string UserId { get; set; } = "";
    public string Period { get; set; } = "";
    public int AmountPaise { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public string? PaymentId { get; set; }
    public DateTimeOffset? PaidAt { get; set; }
}

/// <summary>Orders in a JSON file, like the user store. Paying is idempotent: the first caller wins.</summary>
public sealed class OrderStore(string path)
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    private readonly object _lock = new();
    private List<OrderRecord>? _orders;

    private List<OrderRecord> Load()
    {
        if (_orders is not null) return _orders;
        try { _orders = File.Exists(path) ? JsonSerializer.Deserialize<List<OrderRecord>>(File.ReadAllText(path)) ?? [] : []; }
        catch (Exception ex) when (ex is IOException or JsonException) { _orders = []; }
        return _orders;
    }

    private void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(Load(), Json));
        File.Move(path + ".tmp", path, overwrite: true);
    }

    public void Add(OrderRecord order) { lock (_lock) { Load().Add(order); Save(); } }

    public OrderRecord? Find(string orderId) { lock (_lock) return Load().FirstOrDefault(o => o.OrderId == orderId); }

    public IReadOnlyList<OrderRecord> ForUser(string userId)
    {
        lock (_lock) return Load().Where(o => o.UserId == userId && o.PaidAt is not null).OrderByDescending(o => o.PaidAt).ToList();
    }

    /// <summary>Marks the order paid. False when it was already paid (or doesn't exist), so the caller must not extend twice.</summary>
    public bool MarkPaid(string orderId, string paymentId, DateTimeOffset now)
    {
        lock (_lock)
        {
            var order = Load().FirstOrDefault(o => o.OrderId == orderId);
            if (order is null || order.PaidAt is not null) return false;
            order.PaymentId = paymentId;
            order.PaidAt = now;
            Save();
            return true;
        }
    }

    public void ForgetUser(string userId)
    {
        // Paid orders stay (tax records) but lose the link to the person.
        lock (_lock)
        {
            foreach (var o in Load().Where(o => o.UserId == userId)) o.UserId = "deleted";
            Save();
        }
    }
}

/// <summary>Talks to Razorpay: creates orders and checks the signatures it sends back.</summary>
public sealed class Razorpay(BillingOptions options, HttpClient http)
{
    public static TimeSpan PeriodLength(string period) => period == "yearly" ? TimeSpan.FromDays(365) : TimeSpan.FromDays(30);

    public int PriceFor(string period) => period == "yearly" ? options.ProYearlyPaise : options.ProMonthlyPaise;

    public async Task<string> CreateOrderAsync(int amountPaise, string receipt, string userId, string period, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.razorpay.com/v1/orders");
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic",
            Convert.ToBase64String(Encoding.UTF8.GetBytes($"{options.KeyId}:{options.KeySecret}")));
        request.Content = new StringContent(new JsonObject
        {
            ["amount"] = amountPaise,
            ["currency"] = "INR",
            ["receipt"] = receipt,
            ["notes"] = new JsonObject { ["user"] = userId, ["period"] = period },
        }.ToJsonString(), Encoding.UTF8, "application/json");

        using var response = await http.SendAsync(request, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode) throw new InvalidOperationException($"Razorpay refused the order ({(int)response.StatusCode}).");
        return JsonNode.Parse(body)?["id"]?.GetValue<string>() ?? throw new InvalidOperationException("Razorpay sent no order id.");
    }

    /// <summary>Checkout's signature: HMAC-SHA256(order_id + "|" + payment_id, key secret).</summary>
    public bool CheckoutSignatureValid(string orderId, string paymentId, string signature) =>
        Matches(Hmac(options.KeySecret, $"{orderId}|{paymentId}"), signature);

    /// <summary>Webhook signature: HMAC-SHA256(raw body, webhook secret).</summary>
    public bool WebhookSignatureValid(string rawBody, string signature) =>
        options.WebhookSecret.Length > 0 && Matches(Hmac(options.WebhookSecret, rawBody), signature);

    public static string Hmac(string secret, string message) =>
        Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(message))).ToLowerInvariant();

    private static bool Matches(string expected, string? given) =>
        given is not null && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(given.Trim().ToLowerInvariant()));
}
