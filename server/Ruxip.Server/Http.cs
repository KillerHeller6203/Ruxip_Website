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

    public static async Task<JsonElement> ReadJsonAsync(HttpRequest req)
    {
        try { return await JsonSerializer.DeserializeAsync<JsonElement>(req.Body); }
        catch (JsonException) { return default; }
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
    /// - Behind a hosting proxy (Render, Fly, a load balancer) the connection comes from the proxy;
    ///   the proxy appends the real address as the LAST entry of X-Forwarded-For. Earlier entries
    ///   are whatever the client sent, so they are ignored.
    /// - Otherwise, the connection's own address.
    /// </summary>
    public static string ClientIp(HttpRequest req)
    {
        var o = req.HttpContext.RequestServices.GetService<ServerOptions>();
        if (o is not null && IsWebsite(req, o) && req.Headers[ClientIpHeader].ToString() is { Length: > 0 and < 64 } visitor)
            return "site:" + visitor.Trim();

        var forwarded = req.Headers["X-Forwarded-For"].ToString();
        if (forwarded.Length > 0)
        {
            var last = forwarded.Split(',')[^1].Trim();
            if (last.Length is > 0 and < 64) return last;
        }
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

    public static bool LooksLikeEmail(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return false;
        var at = s.IndexOf('@');
        return at > 0 && at < s.Length - 1 && s.IndexOf('.', at) > at + 1 && !s.Contains(' ');
    }

    public static string Describe(OtpService.VerifyResult result) => result switch
    {
        OtpService.VerifyResult.Expired => "That code has expired. Ask for a new one.",
        OtpService.VerifyResult.TooManyAttempts => "Too many wrong attempts. Ask for a new code.",
        OtpService.VerifyResult.NotFound => "Ask for a code first.",
        _ => "That code is not right.",
    };

    public static int DailyLimitFor(UserRecord user, ServerOptions o) =>
        user.IsPro(DateTimeOffset.UtcNow) ? o.ProDailyTokenLimit : o.DailyTokenLimit;

    public static string PlanName(UserRecord user) => user.IsPro(DateTimeOffset.UtcNow) ? "pro" : "free";
}
