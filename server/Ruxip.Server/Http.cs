using System.Text.Json;
using Ruxip.Server.Auth;

namespace Ruxip.Server;

/// <summary>Small helpers shared by every endpoint file.</summary>
public static class Http
{
    public static IResult Html(string html, int status = 200) =>
        Results.Content(html, "text/html; charset=utf-8", System.Text.Encoding.UTF8, status);

    public static IResult Error(int status, string message) =>
        Results.Json(new { error = new { message } }, statusCode: status);

    /// <summary>An error the app reacts to by its code, not its words (which may be translated later).</summary>
    public static IResult Error(int status, string message, string code) =>
        Results.Json(new { error = new { message, code } }, statusCode: status);

    public const string TrialOverCode = "trial_over";
    public const string TrialOverMessage = "That was your last free try. Sign in to keep using Ruxip: it's free, and you get free credits every day.";

    public static async Task<JsonElement> ReadJsonAsync(HttpRequest req)
    {
        try { return await JsonSerializer.DeserializeAsync<JsonElement>(req.Body); }
        catch (JsonException) { return default; }
    }

    /// <summary>
    /// Caps how much of the body may be read. Checking Content-Length alone let a chunked upload
    /// (which has none) through, up to Kestrel's own 30 MB; with this, reading past the cap fails
    /// and Kestrel answers 413.
    /// </summary>
    public static void LimitBody(HttpRequest req, long maxBytes)
    {
        var feature = req.HttpContext.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpMaxRequestBodySizeFeature>();
        if (feature is { IsReadOnly: false }) feature.MaxRequestBodySize = maxBytes;
    }

    public static string? Str(JsonElement el, string name) =>
        el.ValueKind == JsonValueKind.Object && el.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String
            ? v.GetString()
            : null;

    public static string? BearerToken(HttpRequest req)
    {
        var header = req.Headers.Authorization.ToString();
        return header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? header[7..].Trim() : null;
    }

    public const string SiteHeader = "X-Ruxip-Site";
    public const string ClientIpHeader = "X-Ruxip-Client-IP";

    /// <summary>
    /// The person's IP, for rate limits. Three cases:
    /// - The website's own server calls us for its visitors. It proves itself with the shared
    ///   secret and passes the visitor's IP; without this every website visitor would share one
    ///   limit (the website's IP) and one person could lock everyone out.
    /// - Otherwise, the connection's address. Behind a hosting proxy (Render, Docker, a load
    ///   balancer) the forwarded-headers middleware in Program.cs has already replaced it with the
    ///   real client's address (the one the proxy appended), so it is right there too.
    /// </summary>
    public static string ClientIp(HttpRequest req)
    {
        var o = req.HttpContext.RequestServices.GetService<ServerOptions>();
        if (o is not null && IsWebsite(req, o) && req.Headers[ClientIpHeader].ToString() is { Length: > 0 and < 64 } visitor)
            return "site:" + visitor.Trim();
        return req.HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    }

    /// <summary>The request carries the website's shared secret (compared in fixed time).</summary>
    public static bool IsWebsite(HttpRequest req, ServerOptions o)
    {
        if (o.WebsiteSecret.Length == 0) return false;
        var sent = System.Text.Encoding.UTF8.GetBytes(req.Headers[SiteHeader].ToString());
        var want = System.Text.Encoding.UTF8.GetBytes(o.WebsiteSecret);
        return System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(sent, want);
    }

    public static bool LooksLikeEmail(string? s) => NormalizeEmail(s) is not null;

    /// <summary>
    /// Exactly one plain address, trimmed and lower-cased, or null. This one form is used for
    /// rate limits, codes, accounts and sending, so "Victim@x.com" and "vICTIM@x.com" share one
    /// limit, and a list like "a@x.com, b@y.com" (which would send the code to both) is refused.
    /// </summary>
    public static string? NormalizeEmail(string? s)
    {
        var text = (s ?? "").Trim();
        if (text.Length is 0 or > 254 || text.IndexOfAny([',', ';', ' ', '<', '>', '"', '\r', '\n']) >= 0) return null;
        try
        {
            var parsed = new System.Net.Mail.MailAddress(text);
            if (!string.Equals(parsed.Address, text, StringComparison.Ordinal) || string.IsNullOrEmpty(parsed.Host) || !parsed.Host.Contains('.'))
                return null;
            return parsed.Address.ToLowerInvariant();
        }
        catch (FormatException)
        {
            return null;
        }
    }

    public static string Describe(OtpService.VerifyResult result) => result switch
    {
        OtpService.VerifyResult.Expired => "That code has expired. Ask for a new one.",
        OtpService.VerifyResult.TooManyAttempts => "Too many wrong attempts. Ask for a new code.",
        OtpService.VerifyResult.NotFound => "Ask for a code first.",
        _ => "That code is not right.",
    };

    public static string PlanName(UserRecord user) => user.IsPro(DateTimeOffset.UtcNow) ? "pro" : "free";
}
