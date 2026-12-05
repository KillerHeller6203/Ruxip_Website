using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;

namespace Ruxip.Server.Auth;

/// <summary>
/// Six-digit email codes, held in memory.
///
/// In memory is the right call for these: they live ten minutes, and a server restart
/// losing them only means the user asks for another one. Persisting short-lived
/// secrets to disk buys nothing and gives an attacker somewhere to look.
///
/// Only a hash of the code is kept, for the same reason a password is never stored
/// in the clear — a memory dump should not hand over live codes.
/// </summary>
public sealed class OtpService(TimeSpan lifetime, int maxAttempts = 5)
{
    private sealed record Entry(byte[] CodeHash, DateTimeOffset Expires, int Attempts);

    private readonly ConcurrentDictionary<string, Entry> _codes = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Creates a code for this email and returns it, once, for sending.</summary>
    public string Issue(string email)
    {
        // 6 digits, uniformly distributed. RandomNumberGenerator, not Random.
        var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
        lock (_gate) _codes[email] = new Entry(Hash(code), DateTimeOffset.UtcNow.Add(lifetime), 0);
        return code;
    }

    public enum VerifyResult { Ok, Wrong, Expired, TooManyAttempts, NotFound }

    // Read, check and count happen as one step: without the lock, many wrong guesses sent at
    // once all saw the same attempt count and far more than maxAttempts got checked per code.
    private readonly object _gate = new();

    public VerifyResult Verify(string email, string code)
    {
        lock (_gate)
        {
            if (!_codes.TryGetValue(email, out var entry)) return VerifyResult.NotFound;

            if (entry.Expires < DateTimeOffset.UtcNow)
            {
                _codes.TryRemove(email, out _);
                return VerifyResult.Expired;
            }

            if (entry.Attempts >= maxAttempts)
            {
                _codes.TryRemove(email, out _);
                return VerifyResult.TooManyAttempts;
            }

            if (!CryptographicOperations.FixedTimeEquals(Hash(code), entry.CodeHash))
            {
                // Count the miss, so a six-digit code cannot simply be enumerated.
                _codes[email] = entry with { Attempts = entry.Attempts + 1 };
                return VerifyResult.Wrong;
            }

            // Single use.
            _codes.TryRemove(email, out _);
            return VerifyResult.Ok;
        }
    }

    /// <summary>Drops expired entries. Called on a timer so memory cannot creep.</summary>
    public void Sweep()
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var (key, entry) in _codes)
            if (entry.Expires < now)
                _codes.TryRemove(key, out _);
    }

    private static byte[] Hash(string code) => SHA256.HashData(Encoding.UTF8.GetBytes(code));
}
