using System.Security.Cryptography;
using System.Text.Json;

using Ruxip.Server.Persistence;

namespace Ruxip.Server.Auth;

public sealed class UserRecord
{
    public string Id { get; set; } = "";
    public string Email { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>PBKDF2, "iterations.salt.hash" in base64. Null when the user has no password.</summary>
    public string? PasswordHash { get; set; }

    /// <summary>Day the daily counter refers to, as yyyy-MM-dd UTC.</summary>
    public string QuotaDay { get; set; } = "";

    /// <summary>Daily credits used on <see cref="QuotaDay"/>, in milli-credits (Billing/Credits.cs).</summary>
    public int UsedToday { get; set; }

    /// <summary>Bought credits left, in milli-credits. Used once the day's free (or Pro) credits run out.</summary>
    public long CreditBalance { get; set; }

    /// <summary>When bought credits run out unused: a year after the latest purchase.</summary>
    public DateTimeOffset? CreditsExpireAt { get; set; }

    /// <summary>Bought credits still usable now (0 once they've expired).</summary>
    public long CreditsLeft(DateTimeOffset now) => CreditsExpireAt is { } until && until <= now ? 0 : Math.Max(0, CreditBalance);

    public bool Blocked { get; set; }

    /// <summary>
    /// A try-before-sign-up account for one PC (POST /v1/auth/trial): no email, a few requests
    /// (Server:TrialRequests), no payments. Signing in uses a separate, real account.
    /// </summary>
    public bool IsTrial { get; set; }

    /// <summary>New requests a trial account has made.</summary>
    public int TrialRequests { get; set; }

    /// <summary>"Sign out everywhere": tokens issued at or before this time no longer work.</summary>
    public DateTimeOffset? SignedOutAt { get; set; }

    /// <summary>"pro" while <see cref="PlanUntil"/> is in the future; anything else is Free.</summary>
    public string Plan { get; set; } = "free";
    public DateTimeOffset? PlanUntil { get; set; }

    public bool IsPro(DateTimeOffset now) => Plan == "pro" && PlanUntil > now;

    /// <summary>The name shown in the app, chosen by the user. Null = use the email.</summary>
    public string? DisplayName { get; set; }

    /// <summary>The user's picture: a small PNG or JPEG, base64. Null = none.</summary>
    public string? Avatar { get; set; }

    /// <summary>When the name or picture last changed, so each PC can tell whether its copy is older.</summary>
    public DateTimeOffset? ProfileUpdatedAt { get; set; }
}

/// <summary>
/// A JSON file of users. Deliberately not a database: this is a reference
/// implementation meant to be read in one sitting, and a few thousand users fit
/// comfortably. Swap it for Postgres before you have real traffic — the interface
/// this exposes is small enough that it is an afternoon's work.
///
/// Every mutation rewrites the file under a lock, which is fine at this scale and
/// avoids half-written state.
/// </summary>
public sealed class UserStore(IDocStore<UserRecord> docs)
{
    public UserStore(string path) : this(new JsonFileDocs<UserRecord>(path)) { }

    private readonly object _lock = new();
    private Dictionary<string, UserRecord>? _byEmail;

    private Dictionary<string, UserRecord> Load() =>
        _byEmail ??= docs.Load().GroupBy(u => u.Email, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

    private void Save() => docs.Save(Load().Values.ToList());

    /// <summary>Finds the user, creating one on first sign-in. Email is the identity.</summary>
    public UserRecord GetOrCreate(string email)
    {
        lock (_lock)
        {
            var users = Load();
            if (users.TryGetValue(email, out var existing)) return existing;

            var user = new UserRecord
            {
                Id = Guid.NewGuid().ToString("N"),
                Email = email,
                CreatedAt = DateTimeOffset.UtcNow,
            };

            users[email] = user;
            Save();
            return user;
        }
    }

    public UserRecord? FindByEmail(string email)
    {
        lock (_lock) return Load().GetValueOrDefault(email);
    }

    public UserRecord? FindById(string id)
    {
        lock (_lock) return Load().Values.FirstOrDefault(u => u.Id == id);
    }

    /// <summary>Adds a paid period to the user's Pro time (from today, or from the end of time already paid for).</summary>
    public UserRecord? ExtendPro(string userId, TimeSpan period, DateTimeOffset now)
    {
        lock (_lock)
        {
            var user = Load().Values.FirstOrDefault(u => u.Id == userId);
            if (user is null) return null;
            var from = user.IsPro(now) ? user.PlanUntil!.Value : now;
            user.Plan = "pro";
            user.PlanUntil = from + period;
            Save();
            return user;
        }
    }

    /// <summary>Changes the user's name and/or picture. Returns the updated user, or null when there is none.</summary>
    public UserRecord? UpdateProfile(string userId, Action<UserRecord> change, DateTimeOffset now)
    {
        lock (_lock)
        {
            var user = Load().Values.FirstOrDefault(u => u.Id == userId);
            if (user is null) return null;
            change(user);
            user.ProfileUpdatedAt = now;
            Save();
            return user;
        }
    }

    /// <summary>Removes the account entirely. Returns false when there was none.</summary>
    public bool Delete(string userId)
    {
        lock (_lock)
        {
            var users = Load();
            var user = users.Values.FirstOrDefault(u => u.Id == userId);
            if (user is null) return false;
            users.Remove(user.Email);
            Save();
            return true;
        }
    }

    public void SetPassword(string email, string password)
    {
        lock (_lock)
        {
            var user = GetOrCreateLocked(email);
            user.PasswordHash = HashPassword(password);
            Save();
        }
    }

    /// <summary>
    /// Adds to today's usage and reports whether the user is still inside their
    /// allowance. The counter resets when the UTC day changes.
    /// </summary>
    /// <summary>
    /// Adds what a request really used, ALWAYS, even past the limit: the provider has already
    /// billed it, and parallel requests that passed the check together must all be counted.
    /// </summary>
    public int RecordUsage(string userId, int tokens)
    {
        lock (_lock)
        {
            var user = Load().Values.FirstOrDefault(u => u.Id == userId);
            if (user is null) return 0;
            var today = DateTime.UtcNow.ToString("yyyy-MM-dd");
            if (user.QuotaDay != today)
            {
                user.QuotaDay = today;
                user.UsedToday = 0;
            }
            user.UsedToday += Math.Max(0, tokens);
            Save();
            return user.UsedToday;
        }
    }

    /// <summary>Changes a user under the store's lock and saves. Returns the user, or null when there is none.</summary>
    public UserRecord? Update(string userId, Action<UserRecord> change)
    {
        lock (_lock)
        {
            var user = Load().Values.FirstOrDefault(u => u.Id == userId);
            if (user is null) return null;
            change(user);
            Save();
            return user;
        }
    }

    /// <summary>Makes every token issued until now stop working (all PCs and the website sign in again).</summary>
    public bool SignOutEverywhere(string userId, DateTimeOffset now)
    {
        lock (_lock)
        {
            var user = Load().Values.FirstOrDefault(u => u.Id == userId);
            if (user is null) return false;
            user.SignedOutAt = now;
            Save();
            return true;
        }
    }

    /// <summary>What a request has set aside before it runs: from today's daily credits and from bought ones.</summary>
    public sealed record Hold(string Day, int FromDaily, long FromCredits)
    {
        public long Total => FromDaily + FromCredits;
    }

    /// <summary>
    /// Sets <paramref name="amount"/> aside before the AI is called, in one step with the check:
    /// checking first and counting afterwards let many parallel requests all pass while the count
    /// still looked low. Today's daily credits go first, then bought ones. Null (nothing set aside)
    /// when both together aren't enough. Every hold must be followed by <see cref="Settle"/>.
    /// </summary>
    public Hold? TryHold(string userId, int amount, int dailyLimit, DateTimeOffset now)
    {
        lock (_lock)
        {
            var user = Load().Values.FirstOrDefault(u => u.Id == userId);
            if (user is null) return null;
            var day = RollDay(user, now);
            amount = Math.Max(0, amount);

            var dailyLeft = dailyLimit > 0 ? Math.Max(0, dailyLimit - user.UsedToday) : int.MaxValue;
            var creditsLeft = user.CreditsLeft(now);
            if (amount > dailyLeft + creditsLeft) return null;

            var fromDaily = (int)Math.Min(amount, dailyLeft);
            var fromCredits = amount - fromDaily;
            user.UsedToday += fromDaily;
            user.CreditBalance = creditsLeft - fromCredits;
            Save();
            return new Hold(day, fromDaily, fromCredits);
        }
    }

    /// <summary>
    /// Gives a hold back and charges what the request really cost, the same way round: daily credits
    /// first, then bought ones. What's left beyond both is still counted on the day (the provider has
    /// already billed it), so the next request is refused. Returns the user afterwards.
    /// </summary>
    public UserRecord? Settle(string userId, Hold hold, int actual, int dailyLimit, DateTimeOffset now)
    {
        lock (_lock)
        {
            var user = Load().Values.FirstOrDefault(u => u.Id == userId);
            if (user is null) return null;
            var today = RollDay(user, now);
            if (hold.Day == today) user.UsedToday = Math.Max(0, user.UsedToday - hold.FromDaily);
            var creditsLeft = user.CreditsLeft(now) + hold.FromCredits;

            actual = Math.Max(0, actual);
            var dailyLeft = dailyLimit > 0 ? Math.Max(0, dailyLimit - user.UsedToday) : int.MaxValue;
            var fromDaily = (int)Math.Min(actual, dailyLeft);
            var fromCredits = Math.Min(actual - fromDaily, creditsLeft);
            user.UsedToday += fromDaily + (int)(actual - fromDaily - fromCredits);   // any overrun stays on the day
            user.CreditBalance = creditsLeft - fromCredits;
            Save();
            return user;
        }
    }

    /// <summary>Adds bought credits; they last a year from this purchase (earlier ones are carried along).</summary>
    public UserRecord? AddCredits(string userId, long milli, DateTimeOffset now)
    {
        lock (_lock)
        {
            var user = Load().Values.FirstOrDefault(u => u.Id == userId);
            if (user is null) return null;
            user.CreditBalance = user.CreditsLeft(now) + Math.Max(0, milli);
            user.CreditsExpireAt = now.AddDays(365);
            Save();
            return user;
        }
    }

    /// <summary>Starts a new day's count at UTC midnight. Returns today's key.</summary>
    private static string RollDay(UserRecord user, DateTimeOffset now)
    {
        var today = now.UtcDateTime.ToString("yyyy-MM-dd");
        if (user.QuotaDay != today)
        {
            user.QuotaDay = today;
            user.UsedToday = 0;
        }
        return today;
    }

    public bool TryConsumeQuota(string userId, int tokens, int dailyLimit, out int usedToday)
    {
        lock (_lock)
        {
            var user = Load().Values.FirstOrDefault(u => u.Id == userId);
            if (user is null) { usedToday = 0; return false; }

            var today = DateTime.UtcNow.ToString("yyyy-MM-dd");
            if (user.QuotaDay != today)
            {
                user.QuotaDay = today;
                user.UsedToday = 0;
            }

            usedToday = user.UsedToday;
            if (dailyLimit > 0 && usedToday >= dailyLimit) return false;

            user.UsedToday += Math.Max(0, tokens);
            usedToday = user.UsedToday;
            Save();
            return true;
        }
    }

    private UserRecord GetOrCreateLocked(string email)
    {
        var users = Load();
        if (users.TryGetValue(email, out var existing)) return existing;

        var user = new UserRecord
        {
            Id = Guid.NewGuid().ToString("N"),
            Email = email,
            CreatedAt = DateTimeOffset.UtcNow,
        };
        users[email] = user;
        return user;
    }

    // ---------- passwords ----------

    private const int Iterations = 210_000;   // OWASP guidance for PBKDF2-HMAC-SHA256

    public static string HashPassword(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, 32);
        return $"{Iterations}.{Convert.ToBase64String(salt)}.{Convert.ToBase64String(hash)}";
    }

    public static bool VerifyPassword(string password, string? stored)
    {
        if (string.IsNullOrWhiteSpace(stored)) return false;

        var parts = stored.Split('.');
        if (parts.Length != 3 || !int.TryParse(parts[0], out var iterations)) return false;

        try
        {
            var salt = Convert.FromBase64String(parts[1]);
            var expected = Convert.FromBase64String(parts[2]);
            var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, expected.Length);

            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
