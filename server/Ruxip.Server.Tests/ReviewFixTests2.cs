using Ruxip.Server.Auth;
using Ruxip.Server.Persistence;
using Ruxip.Server.Support;

namespace Ruxip.Server.Tests;

public class ReviewFixTests2 : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "rx-review2-" + Guid.NewGuid().ToString("N"));
    public ReviewFixTests2() => Directory.CreateDirectory(_dir);
    public void Dispose() { try { Directory.Delete(_dir, true); } catch (IOException) { } }

    [Fact]
    public void Parallel_wrong_guesses_still_stop_at_the_attempt_limit()
    {
        var otp = new OtpService(TimeSpan.FromMinutes(10), maxAttempts: 5);
        var code = otp.Issue("a@example.com");
        var wrong = code == "000000" ? "111111" : "000000";

        var results = new System.Collections.Concurrent.ConcurrentBag<OtpService.VerifyResult>();
        Parallel.For(0, 200, _ => results.Add(otp.Verify("a@example.com", wrong)));

        Assert.True(results.Count(r => r == OtpService.VerifyResult.Wrong) <= 5);
        Assert.Equal(OtpService.VerifyResult.NotFound, otp.Verify("a@example.com", code));   // the code is gone, not still guessable
    }

    [Theory]
    [InlineData("Victim@Example.com", "victim@example.com")]
    [InlineData("  a.b+tag@x.co  ", "a.b+tag@x.co")]
    public void Addresses_are_normalised(string input, string expected) => Assert.Equal(expected, Http.NormalizeEmail(input));

    [Theory]
    [InlineData("a@x.com, b@y.com")]
    [InlineData("a@x.com;b@y.com")]
    [InlineData("Name <a@x.com>")]
    [InlineData("a@x.com\nBcc: b@y.com")]
    [InlineData("no-at-sign")]
    [InlineData("a@localhost")]
    [InlineData("")]
    public void Lists_and_odd_addresses_are_refused(string input) => Assert.Null(Http.NormalizeEmail(input));

    [Fact]
    public void Subjects_lose_line_breaks()
    {
        Assert.Equal("Help me please", SmtpEmailSender.OneLine("Help\r\nme\nplease"));
        var store = new SupportStore(Path.Combine(_dir, "support.json"));
        var key = new string('k', 40);
        var t = store.Create(key, null, "a@x.com", "line one\nline two", "body", null);
        Assert.DoesNotContain('\n', t.Subject);
    }

    [Fact]
    public void Deleting_an_account_removes_its_tickets()
    {
        var store = new SupportStore(Path.Combine(_dir, "support.json"));
        var key = new string('k', 40);
        store.Create(key, "user-1", "a@x.com", "s", "mine", null);
        store.Create(key, "user-2", "b@x.com", "s", "theirs", null);
        Assert.Equal(1, store.ForgetUser("user-1"));
        Assert.Single(store.All());
    }

    [Fact]
    public void A_damaged_users_file_is_kept_before_anything_overwrites_it()
    {
        var path = Path.Combine(_dir, "users.json");
        File.WriteAllText(path, "[{ broken");
        var users = new UserStore(path);
        users.GetOrCreate("new@x.com");   // saves
        Assert.Single(Directory.GetFiles(_dir, "users.json.damaged-*"));
        Assert.Equal("[{ broken", File.ReadAllText(Directory.GetFiles(_dir, "users.json.damaged-*")[0]));
    }

    [Fact]
    public void Real_usage_is_counted_even_past_the_limit()
    {
        var users = new UserStore(new JsonFileDocs<UserRecord>(Path.Combine(_dir, "u.json")));
        var id = users.GetOrCreate("a@x.com").Id;
        users.RecordUsage(id, 900);
        Assert.Equal(1_400, users.RecordUsage(id, 500));   // past a 1,000 limit, still recorded
        Assert.False(users.TryConsumeQuota(id, 0, 1_000, out _));
    }
}
