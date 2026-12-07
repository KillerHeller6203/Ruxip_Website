using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Ruxip.Server.Support;

// POST /v1/stats: the apps' opt-in, anonymous counts. GET /admin/stats: everything in one page.
public static partial class SupportEndpoints
{
    public const int MaxStatsBytes = 64 * 1024;

    [GeneratedRegex("^[a-z][a-z0-9_]{0,47}$")]
    private static partial Regex ActionName();

    private static void MapStats(WebApplication app, SupportOptions options)
    {
        app.MapPost("/v1/stats", async (HttpRequest req, MetricsStore metrics, RateLimiter limiter) =>
        {
            if (!limiter.Allow($"stats-ip:{Ip(req)}", 20, TimeSpan.FromDays(1))) return Error(429, "Too many reports.");
            if (req.ContentLength is null or > MaxStatsBytes) return Error(413, "That report is too big.");
            Http.LimitBody(req, MaxStatsBytes);
            var body = await ReadJson(req);
            if (body.ValueKind != JsonValueKind.Object || !body.TryGetProperty("days", out var days) || days.ValueKind != JsonValueKind.Array)
                return Error(400, "Send { days: [...] }.");

            var today = DateTime.UtcNow.Date;
            foreach (var day in days.EnumerateArray().Take(31))
            {
                if (day.ValueKind != JsonValueKind.Object) continue;
                // Only real, recent days: no writing into next year or 2001.
                if (!DateTime.TryParseExact(Str(day, "Day") ?? Str(day, "day"), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var date) ||
                    date > today || date < today.AddDays(-35))
                    continue;

                var requests = Count(day, "Requests");
                var local = Count(day, "Local");
                var errors = Count(day, "Errors");
                var noAction = Count(day, "NoAction");
                var actions = new List<(string Name, int Ok, int Failed)>();
                if (Prop(day, "Actions") is { ValueKind: JsonValueKind.Object } list)
                    foreach (var a in list.EnumerateObject().Take(300))
                        if (ActionName().IsMatch(a.Name) && a.Value.ValueKind == JsonValueKind.Object)
                            actions.Add((a.Name, Count(a.Value, "Ok"), Count(a.Value, "Failed")));

                metrics.Change(m =>
                {
                    m.Reports++;
                    m.AppRequests += requests;
                    m.AppLocal += Math.Min(local, requests);
                    m.AppErrors += errors;
                    m.AppNoAction += noAction;
                    foreach (var (name, ok, failed) in actions)
                    {
                        if (!m.Actions.TryGetValue(name, out var t)) m.Actions[name] = t = new ActionTally();
                        t.Ok += ok;
                        t.Failed += failed;
                    }
                }, date.ToString("yyyy-MM-dd"));
            }
            return Results.Ok(new { ok = true });
        });

        app.MapGet("/admin/stats", (HttpRequest req, MetricsStore metrics, ServerOptions o) =>
            AdminGate(req, app, options) ?? Html(StatsPage(metrics.Recent(30), o)));
    }

    /// <summary>A count from the apps: a whole number, 0..100,000 (anything else is ignored as 0).</summary>
    private static int Count(JsonElement el, string name) =>
        Prop(el, name) is { ValueKind: JsonValueKind.Number } v && v.TryGetInt32(out var n) && n is >= 0 and <= 100_000 ? n : 0;

    /// <summary>A property by name, either "Requests" or "requests".</summary>
    private static JsonElement? Prop(JsonElement el, string name) =>
        el.TryGetProperty(name, out var v) ? v
        : el.TryGetProperty(char.ToLowerInvariant(name[0]) + name[1..], out var w) ? w : null;

    private static string StatsPage(List<DailyMetrics> days, ServerOptions o)
    {
        static string Pct(double part, double whole) => whole <= 0 ? "–" : $"{100 * part / whole:0}%";
        static string Usd(double micro) => $"${micro / 1_000_000:0.00}";

        var rows = new StringBuilder();
        foreach (var d in days)
            rows.Append($"<tr><td>{E(d.Day)}</td><td>{d.Requests}</td><td>{d.TrialRequests}</td><td>{d.ProRequests}</td><td>{d.CreditRequests}</td>" +
                        $"<td>{d.Active.Count}</td><td>{Usd(d.CostMicroUsd)}</td><td>{(d.Active.Count > 0 ? Usd(d.CostMicroUsd / d.Active.Count) : "–")}</td>" +
                        $"<td>{Pct(d.AppLocal, d.AppRequests)}</td><td>{Pct(d.AppErrors, d.AppRequests)}</td><td>{Pct(d.AppNoAction, d.AppRequests)}</td>" +
                        $"<td>{d.TrialsStarted}</td><td>{d.SignUps}</td><td>{d.PackSales}</td><td>{d.ProSales}</td><td>₹{d.RevenuePaise / 100.0:N0}</td></tr>");

        var week = days.Where(d => string.CompareOrdinal(d.Day, DateTime.UtcNow.AddDays(-7).ToString("yyyy-MM-dd")) > 0).ToList();
        var failing = week.SelectMany(d => d.Actions)
            .GroupBy(a => a.Key)
            .Select(g => (Name: g.Key, Ok: g.Sum(a => a.Value.Ok), Failed: g.Sum(a => a.Value.Failed)))
            .Where(a => a.Failed > 0)
            .OrderByDescending(a => a.Failed / (double)(a.Ok + a.Failed)).ThenByDescending(a => a.Failed)
            .Take(15);
        var failRows = new StringBuilder();
        foreach (var a in failing)
            failRows.Append($"<tr><td>{E(a.Name)}</td><td>{a.Ok + a.Failed}</td><td>{a.Failed}</td><td>{Pct(a.Failed, a.Ok + a.Failed)}</td></tr>");

        var cost = week.Sum(d => d.CostMicroUsd);
        var revenue = week.Sum(d => d.RevenuePaise) / 100.0;
        var trials = week.Sum(d => d.TrialsStarted);
        var signUps = week.Sum(d => d.SignUps);

        var summary =
            $"<p class=\"meta\">Last 7 days: {week.Sum(d => d.Requests):N0} requests · AI cost {Usd(cost)} · revenue ₹{revenue:N0} · " +
            $"trials {trials} → sign-ups {signUps} ({Pct(signUps, trials)}). One credit = ${o.CreditMicroUsd / 1_000_000.0:0.####} of AI cost; " +
            $"free {o.DailyCredits}/day, Pro {o.ProDailyCredits}/day. App columns come only from people who agreed to send counts.</p>";

        return Page("Numbers",
            "<p class=\"meta\"><a href=\"/admin/support\">Support</a> · <a href=\"/admin/crashes\">Crash reports</a></p>" + summary +
            "<table><tr><th>Day</th><th>Requests</th><th>Trial</th><th>Pro</th><th>Used bought credits</th><th>Active</th>" +
            "<th>AI cost</th><th>Cost / active</th><th>Done locally</th><th>Errors</th><th>Words only</th>" +
            $"<th>Trials</th><th>Sign-ups</th><th>Packs</th><th>Pro</th><th>Revenue</th></tr>{rows}</table>" +
            "<h2>Actions that fail most (7 days)</h2>" +
            (failRows.Length == 0 ? "<p>No failures reported.</p>" : $"<table><tr><th>Action</th><th>Runs</th><th>Failed</th><th>Rate</th></tr>{failRows}</table>"));
    }
}
