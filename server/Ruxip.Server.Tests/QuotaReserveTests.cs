using Ruxip.Server.Auth;

namespace Ruxip.Server.Tests;

/// <summary>
/// Credits are set aside before the AI is called (daily credits first, then bought ones), so
/// parallel requests can't overshoot, and the hold is swapped for the real cost afterwards.
/// </summary>
public class QuotaReserveTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "rx-quota-" + Guid.NewGuid().ToString("N"));
    public QuotaReserveTests() => Directory.CreateDirectory(_dir);
    public void Dispose() { try { Directory.Delete(_dir, true); } catch (IOException) { } }

    private static readonly DateTimeOffset Now = new(2026, 12, 7, 10, 0, 0, TimeSpan.Zero);

    private (UserStore users, string id) NewUser()
    {
        var users = new UserStore(Path.Combine(_dir, "users.json"));
        return (users, users.GetOrCreate("a@example.com").Id);
    }

    [Fact]
    public void Parallel_requests_cannot_hold_more_than_there_is()
    {
        var (users, id) = NewUser();
        users.AddCredits(id, 20_000, Now);
        var granted = 0;
        Parallel.For(0, 60, i => { if (users.TryHold(id, 9_000, 60_000, Now) is not null) Interlocked.Increment(ref granted); });
        Assert.Equal(8, granted);   // 60,000 daily + 20,000 bought = 80,000: eight holds of 9,000 fit, the ninth doesn't
    }

    [Fact]
    public void Daily_credits_go_first_then_bought_ones()
    {
        var (users, id) = NewUser();
        users.AddCredits(id, 5_000, Now);
        var hold = users.TryHold(id, 12_000, 10_000, Now)!;
        Assert.Equal((10_000, 2_000L), (hold.FromDaily, hold.FromCredits));
        var after = users.Settle(id, hold, 11_000, 10_000, Now)!;
        Assert.Equal(10_000, after.UsedToday);
        Assert.Equal(4_000, after.CreditBalance);
    }

    [Fact]
    public void A_failed_request_gives_everything_back()
    {
        var (users, id) = NewUser();
        users.AddCredits(id, 5_000, Now);
        var hold = users.TryHold(id, 12_000, 10_000, Now)!;
        var after = users.Settle(id, hold, 0, 10_000, Now)!;
        Assert.Equal((0, 5_000L), (after.UsedToday, after.CreditBalance));
    }

    [Fact]
    public void A_cost_past_everything_is_still_counted_on_the_day()
    {
        var (users, id) = NewUser();
        var hold = users.TryHold(id, 1_000, 10_000, Now)!;
        var after = users.Settle(id, hold, 14_000, 10_000, Now)!;   // the provider already billed it
        Assert.Equal(14_000, after.UsedToday);
        Assert.Null(users.TryHold(id, 1, 10_000, Now));
    }

    [Fact]
    public void A_hold_from_yesterday_is_not_taken_off_today()
    {
        // RecordUsage uses the real clock, so this test must too (a fixed date breaks it the next day).
        var (users, id) = NewUser();
        var now = DateTimeOffset.UtcNow;
        var hold = users.TryHold(id, 5_000, 10_000, now.AddDays(-1))!;
        users.RecordUsage(id, 3_000);   // today
        Assert.Equal(3_800, users.Settle(id, hold, 800, 10_000, now)!.UsedToday);
    }

    [Fact]
    public void Bought_credits_expire_a_year_after_the_latest_purchase()
    {
        var (users, id) = NewUser();
        users.AddCredits(id, 50_000, Now);
        users.AddCredits(id, 10_000, Now.AddDays(200));               // carries the first pack along
        var user = users.FindById(id)!;
        Assert.Equal(60_000, user.CreditsLeft(Now.AddDays(500)));
        Assert.Equal(0, user.CreditsLeft(Now.AddDays(566)));
    }
}
