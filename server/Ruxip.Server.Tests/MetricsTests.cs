using Ruxip.Server.Support;

namespace Ruxip.Server.Tests;

public class MetricsTests
{
    [Fact]
    public void Days_add_up_and_active_users_are_hashed_not_listed()
    {
        var dir = Path.Combine(Path.GetTempPath(), "rx-metrics-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var store = new MetricsStore(new Persistence.JsonFileDocs<DailyMetrics>(Path.Combine(dir, "metrics.json")));
            store.Change(m => { m.Requests++; m.Active.Add(MetricsStore.Mark("user-1")); });
            store.Change(m => { m.Requests++; m.Active.Add(MetricsStore.Mark("user-1")); });
            var today = Assert.Single(store.Recent(1));
            Assert.Equal(2, today.Requests);
            Assert.Single(today.Active);
            Assert.DoesNotContain("user-1", File.ReadAllText(Path.Combine(dir, "metrics.json")));
        }
        finally { Directory.Delete(dir, true); }
    }
}
