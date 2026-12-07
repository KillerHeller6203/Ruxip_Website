using System.Security.Cryptography;
using System.Text;
using Ruxip.Server.Persistence;

namespace Ruxip.Server.Support;

/// <summary>How often one kind of action ran on people's PCs, and how often it failed (from the apps' opt-in counts).</summary>
public sealed class ActionTally
{
    public int Ok { get; set; }
    public int Failed { get; set; }
}

/// <summary>
/// One day of numbers for /admin/stats. The server's own (requests, AI cost, trials, sign-ups,
/// sales) are counted as they happen. The app counts (local share, failing actions) only come from
/// people who said yes on their PC, and carry nothing that identifies them.
/// </summary>
public sealed class DailyMetrics
{
    public string Day { get; set; } = "";

    // ---- the server's own ----
    public int Requests { get; set; }
    public int TrialRequests { get; set; }
    public int ProRequests { get; set; }
    /// <summary>Requests that used bought credits (some or all).</summary>
    public int CreditRequests { get; set; }
    /// <summary>Calls to the AI (one request can take several: plan, run, answer).</summary>
    public int AiCalls { get; set; }
    public double CostMicroUsd { get; set; }
    /// <summary>Accounts that made a request today, as short one-way hashes: for "cost per active user".</summary>
    public HashSet<string> Active { get; set; } = [];
    public int TrialsStarted { get; set; }
    public int SignUps { get; set; }
    public int PackSales { get; set; }
    public int ProSales { get; set; }
    public long RevenuePaise { get; set; }

    // ---- from the apps, opt-in ----
    public int Reports { get; set; }
    public int AppRequests { get; set; }
    public int AppLocal { get; set; }
    public int AppErrors { get; set; }
    public int AppNoAction { get; set; }
    public Dictionary<string, ActionTally> Actions { get; set; } = [];
}

public sealed class MetricsStore(IDocStore<DailyMetrics> docs)
{
    private readonly object _lock = new();
    private List<DailyMetrics>? _days;

    private List<DailyMetrics> Load() => _days ??= docs.Load();

    /// <summary>Changes one day's numbers (today unless given) and saves. Never throws: numbers must not break requests.</summary>
    public void Change(Action<DailyMetrics> change, string? day = null)
    {
        try
        {
            lock (_lock)
            {
                var key = day ?? DateTime.UtcNow.ToString("yyyy-MM-dd");
                var days = Load();
                var entry = days.FirstOrDefault(d => d.Day == key);
                if (entry is null) days.Add(entry = new DailyMetrics { Day = key });
                change(entry);
                // A year is plenty for spotting trends.
                if (days.Count > 400) days.RemoveAll(d => string.CompareOrdinal(d.Day, DateTime.UtcNow.AddDays(-400).ToString("yyyy-MM-dd")) < 0);
                docs.Save(days);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or System.Data.Common.DbException)
        {
            Console.Error.WriteLine($"warn: usage numbers could not be saved: {ex.Message}");
        }
    }

    public List<DailyMetrics> Recent(int days)
    {
        lock (_lock)
        {
            var from = DateTime.UtcNow.AddDays(-days).ToString("yyyy-MM-dd");
            return Load().Where(d => string.CompareOrdinal(d.Day, from) > 0).OrderByDescending(d => d.Day).ToList();
        }
    }

    /// <summary>A short one-way stand-in for an account id, so active users can be counted without listing them.</summary>
    public static string Mark(string userId) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("ruxip-active:" + userId)))[..10];
}
