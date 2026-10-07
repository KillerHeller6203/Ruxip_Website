using System.Text;
using System.Text.Json;

namespace AiWindowsHelper.Server.Support;

/// <summary>One crash as the app sends it (already scrubbed of names and paths on the PC).</summary>
public sealed record CrashEntry(string Id, DateTimeOffset When, string AppVersion, string Windows, string Where, string Type, string Message, string Stack)
{
    public DateTimeOffset Received { get; init; }
}

/// <summary>Crashes from the apps, newest last, in crashes.jsonl. Only the newest few thousand are kept.</summary>
public sealed class CrashLog(string path)
{
    public const int MaxKept = 3000;
    public const int MaxBytes = 32 * 1024;
    private readonly object _lock = new();

    public void Add(CrashEntry entry)
    {
        lock (_lock)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            File.AppendAllText(path, JsonSerializer.Serialize(entry) + "\n");
            var lines = File.ReadAllLines(path);
            if (lines.Length > MaxKept + 200) File.WriteAllLines(path, lines[^MaxKept..]);
        }
    }

    public List<CrashEntry> Recent(int max = 200)
    {
        lock (_lock)
        {
            if (!File.Exists(path)) return [];
            var list = new List<CrashEntry>();
            foreach (var line in File.ReadLines(path))
            {
                try { if (JsonSerializer.Deserialize<CrashEntry>(line) is { } e) list.Add(e); }
                catch (JsonException) { }
            }
            return list.TakeLast(max).Reverse().ToList();
        }
    }

    /// <summary>Trims each field so one odd report cannot fill the disk.</summary>
    public static CrashEntry Clean(CrashEntry e, DateTimeOffset now) => new(
        Cut(e.Id, 40), e.When, Cut(e.AppVersion, 40), Cut(e.Windows, 120), Cut(e.Where, 80), Cut(e.Type, 200), Cut(e.Message, 600), Cut(e.Stack, 9000))
    { Received = now };

    private static string Cut(string? s, int max) => s is null ? "" : s.Length <= max ? s : s[..max];
}

public static partial class SupportEndpoints
{
    private static void MapCrashes(WebApplication app, SupportOptions options)
    {
        // The app, only when the user allowed crash reports. No sign-in needed; limited per address.
        app.MapPost("/v1/crashes", async (HttpRequest req, CrashLog log, RateLimiter limiter) =>
        {
            if (!limiter.Allow($"crash-ip:{Ip(req)}", 30, TimeSpan.FromHours(1)))
                return Error(429, "Too many crash reports. Try again later.");
            if (req.ContentLength is null or > CrashLog.MaxBytes) return Error(413, "That report is too big.");

            CrashEntry? entry;
            try { entry = await JsonSerializer.DeserializeAsync<CrashEntry>(req.Body, new JsonSerializerOptions(JsonSerializerDefaults.Web)); }
            catch (JsonException) { entry = null; }
            if (entry is null || string.IsNullOrWhiteSpace(entry.Type)) return Error(400, "That is not a crash report.");

            log.Add(CrashLog.Clean(entry, DateTimeOffset.UtcNow));
            return Results.NoContent();
        });

        // You: the newest crashes, grouped by where they happened.
        app.MapGet("/admin/crashes", (HttpRequest req, CrashLog log) =>
        {
            if (AdminGate(req, app, options) is { } refused) return refused;
            var recent = log.Recent();
            var groups = new StringBuilder();
            foreach (var g in recent.GroupBy(c => (c.Type, c.Where)).OrderByDescending(g => g.Count()))
                groups.Append($"<tr><td>{g.Count()}</td><td>{E(g.Key.Type)}</td><td>{E(g.Key.Where)}</td><td>{g.Max(c => c.Received):yyyy-MM-dd HH:mm}</td></tr>");
            var items = new StringBuilder();
            foreach (var c in recent.Take(50))
                items.Append($"<div class=\"msg\"><div class=\"who\">{c.Received:yyyy-MM-dd HH:mm} UTC · Ruxip {E(c.AppVersion)} · {E(c.Windows)} · {E(c.Where)}</div>" +
                             $"<div><b>{E(c.Type)}</b>: {E(c.Message)}</div><details><summary>Stack</summary><div class=\"text\">{E(c.Stack)}</div></details></div>");
            return Html(Page("Crashes", recent.Count == 0
                ? "<p>No crashes reported.</p>"
                : $"<p class=\"meta\"><a href=\"/admin/support\">Support</a></p><table><tr><th>Count</th><th>Type</th><th>Where</th><th>Last</th></tr>{groups}</table><h2>Newest</h2>{items}"));
        });
    }
}
