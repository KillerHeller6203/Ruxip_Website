using System.Security.Cryptography;
using System.Text;

namespace Ruxip.Server.Auth;

/// <summary>
/// Issues and checks the bearer tokens the desktop app carries.
///
/// Format: base64url(userId|expiryUnix) + "." + base64url(HMAC-SHA256 of that)
///
/// Signed rather than random-and-stored, so checking one is a hash instead of a disk
/// read, and a restart does not sign everyone out. The trade-off is that a token
/// cannot be revoked individually before it expires — so they are short-lived, and
/// bumping the signing secret invalidates every token at once if that is ever needed.
/// </summary>
public sealed class TokenService(byte[] signingKey, TimeSpan lifetime)
{
    /// <summary>
    /// When a user last chose "sign out everywhere" (null: never). Set once at start-up from the
    /// user store, so every endpoint that checks a token also honours it. A token's issue time is
    /// its expiry minus the lifetime.
    /// </summary>
    public Func<string, DateTimeOffset?>? SignedOutAt { get; set; }

    public string Issue(string userId)
    {
        var expiry = DateTimeOffset.UtcNow.Add(lifetime).ToUnixTimeSeconds();
        var payload = $"{userId}|{expiry}";
        var encoded = Base64Url(Encoding.UTF8.GetBytes(payload));

        return $"{encoded}.{Base64Url(Sign(encoded))}";
    }

    /// <summary>Returns the user id, or null if the token is forged, altered or expired.</summary>
    public string? Validate(string? token)
    {
        if (string.IsNullOrWhiteSpace(token)) return null;

        var dot = token.IndexOf('.');
        if (dot <= 0 || dot == token.Length - 1) return null;

        var encoded = token[..dot];
        var signature = token[(dot + 1)..];

        // Both halves are decoded inside the guard: these arrive from the open
        // internet, and a token that is not base64 at all must come back as "no"
        // rather than as a FormatException escaping into a 500.
        string payload;
        try
        {
            // Constant-time, so a near-miss signature cannot be refined by timing.
            if (!CryptographicOperations.FixedTimeEquals(FromBase64Url(signature), Sign(encoded)))
                return null;

            payload = Encoding.UTF8.GetString(FromBase64Url(encoded));
        }
        catch (FormatException) { return null; }

        var bar = payload.LastIndexOf('|');
        if (bar <= 0) return null;

        if (!long.TryParse(payload[(bar + 1)..], out var expiry)) return null;
        if (DateTimeOffset.FromUnixTimeSeconds(expiry) < DateTimeOffset.UtcNow) return null;

        var userId = payload[..bar];
        if (SignedOutAt?.Invoke(userId) is { } cutoff &&
            DateTimeOffset.FromUnixTimeSeconds(expiry) - lifetime <= cutoff)
            return null;

        return userId;
    }

    private byte[] Sign(string encoded) =>
        HMACSHA256.HashData(signingKey, Encoding.UTF8.GetBytes(encoded));

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).Replace('+', '-').Replace('/', '_').TrimEnd('=');

    private static byte[] FromBase64Url(string s)
    {
        var padded = s.Replace('-', '+').Replace('_', '/');
        padded += new string('=', (4 - padded.Length % 4) % 4);
        return Convert.FromBase64String(padded);
    }

    /// <summary>
    /// Loads the signing secret, creating one on first run. Keeping it on disk means
    /// tokens survive a restart; losing the file just signs everyone out.
    /// </summary>
    /// <summary>True after <see cref="LoadOrCreateKey"/> had to make a new key (everyone signed in before is signed out).</summary>
    public static bool CreatedNewKey { get; private set; }

    /// <summary>The key from Server:SigningKey (base64, at least 32 bytes), for hosts whose disk doesn't last.</summary>
    public static byte[] KeyFromSetting(string base64)
    {
        byte[] key;
        try { key = Convert.FromBase64String(base64.Trim()); }
        catch (FormatException) { throw new InvalidOperationException("Server:SigningKey must be base64 (make one with: openssl rand -base64 64)."); }
        if (key.Length < 32) throw new InvalidOperationException("Server:SigningKey is too short: use at least 32 bytes (openssl rand -base64 64).");
        return key;
    }

    public static byte[] LoadOrCreateKey(string path)
    {
        if (File.Exists(path))
        {
            var existing = File.ReadAllBytes(path);
            if (existing.Length >= 32) return existing;
        }

        CreatedNewKey = true;
        var key = RandomNumberGenerator.GetBytes(64);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        File.WriteAllBytes(path, key);
        return key;
    }
}
