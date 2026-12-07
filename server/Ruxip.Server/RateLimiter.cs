using System.Collections.Concurrent;

namespace Ruxip.Server;

/// <summary>
/// A fixed-window counter keyed by whatever you pass in — an IP, an email, a user id.
///
/// Someone will find this endpoint and try to use it as a free LLM API, or to
/// enumerate which email addresses have accounts. Rate limiting is not optional
/// on a public auth surface; it is the difference between a nuisance and a bill.
/// </summary>
public sealed class RateLimiter
{
    private sealed record Window(DateTimeOffset Start, int Count);

    private readonly ConcurrentDictionary<string, Window> _windows = new();

    /// <returns>True if this request is allowed; false when the caller is over the limit.</returns>
    public bool Allow(string key, int limit, TimeSpan period)
    {
        var now = DateTimeOffset.UtcNow;

        var updated = _windows.AddOrUpdate(key,
            _ => new Window(now, 1),
            (_, existing) => now - existing.Start > period
                ? new Window(now, 1)
                : existing with { Count = existing.Count + 1 });

        return updated.Count <= limit;
    }

    /// <summary>True when <paramref name="key"/> is already over the limit, without counting this look.</summary>
    public bool IsOver(string key, int limit, TimeSpan period) =>
        _windows.TryGetValue(key, out var w) && DateTimeOffset.UtcNow - w.Start <= period && w.Count >= limit;

    /// <summary>Drops windows that have long since expired, so memory cannot creep.</summary>
    public void Sweep(TimeSpan olderThan)
    {
        var cutoff = DateTimeOffset.UtcNow - olderThan;
        foreach (var (key, window) in _windows)
            if (window.Start < cutoff)
                _windows.TryRemove(key, out _);
    }
}
