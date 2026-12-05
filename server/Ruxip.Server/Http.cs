using System.Text.Json;
using Ruxip.Server.Auth;

namespace Ruxip.Server;

/// <summary>Small helpers shared by every endpoint file.</summary>
internal static class Http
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

    public static string ClientIp(HttpRequest req) => req.HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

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
