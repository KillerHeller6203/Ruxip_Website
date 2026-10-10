using AiWindowsHelper.Server.Support;

namespace AiWindowsHelper.Server.Tests;

/// <summary>Crash reports from the apps: kept small, newest first, and trimmed so one odd report can't fill the disk.</summary>
public class CrashLogTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"crashes-{Guid.NewGuid():N}.jsonl");

    public void Dispose()
    {
        if (File.Exists(_path)) File.Delete(_path);
    }

    private static CrashEntry Entry(string id, string stack = "at Ruxip") =>
        new(id, DateTimeOffset.UtcNow, "1.0", "Windows 11", "window", "System.InvalidOperationException", "boom", stack);

    [Fact]
    public void Reports_come_back_newest_first_and_are_trimmed()
    {
        var log = new CrashLog(_path);
        log.Add(CrashLog.Clean(Entry("a"), DateTimeOffset.UtcNow));
        log.Add(CrashLog.Clean(Entry("b", new string('x', 20_000)), DateTimeOffset.UtcNow));

        var recent = log.Recent();
        Assert.Equal("b", recent[0].Id);
        Assert.Equal("a", recent[1].Id);
        Assert.Equal(9000, recent[0].Stack.Length);
    }

    [Fact]
    public void Only_the_newest_few_thousand_are_kept()
    {
        var log = new CrashLog(_path);
        for (var i = 0; i < CrashLog.MaxKept + 250; i++) log.Add(Entry("r" + i));
        Assert.True(File.ReadAllLines(_path).Length <= CrashLog.MaxKept + 200);
        Assert.Equal("r" + (CrashLog.MaxKept + 249), log.Recent(1)[0].Id);
    }
}
