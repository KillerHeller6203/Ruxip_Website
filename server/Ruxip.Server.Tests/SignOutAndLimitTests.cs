using Ruxip.Server.Auth;

namespace Ruxip.Server.Tests;

public class SignOutAndLimitTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "rx-signout-" + Guid.NewGuid().ToString("N"));
    public SignOutAndLimitTests() => Directory.CreateDirectory(_dir);
    public void Dispose() { try { Directory.Delete(_dir, true); } catch (IOException) { } }

    [Fact]
    public void Sign_out_everywhere_kills_older_tokens_only()
    {
        var users = new UserStore(Path.Combine(_dir, "users.json"));
        var id = users.GetOrCreate("a@example.com").Id;
        var tokens = new TokenService(new byte[32], TimeSpan.FromDays(30)) { SignedOutAt = u => users.FindById(u)?.SignedOutAt };

        var old = tokens.Issue(id);
        Assert.Equal(id, tokens.Validate(old));

        users.SignOutEverywhere(id, DateTimeOffset.UtcNow.AddSeconds(1));   // a moment later, as in real life
        Assert.Null(tokens.Validate(old));

        users.SignOutEverywhere(id, DateTimeOffset.UtcNow.AddSeconds(-5));  // signed out a while ago
        Assert.Equal(id, tokens.Validate(tokens.Issue(id)));
    }

    [Fact]
    public void Without_a_hook_tokens_work_as_before()
    {
        var tokens = new TokenService(new byte[32], TimeSpan.FromDays(30));
        Assert.Equal("u1", tokens.Validate(tokens.Issue("u1")));
    }

    [Fact]
    public void Peeking_at_a_limit_does_not_count()
    {
        var limiter = new RateLimiter();
        for (var i = 0; i < 3; i++) Assert.False(limiter.IsOver("k", 3, TimeSpan.FromMinutes(1)));
        for (var i = 0; i < 3; i++) limiter.Allow("k", 3, TimeSpan.FromMinutes(1));
        Assert.True(limiter.IsOver("k", 3, TimeSpan.FromMinutes(1)));
    }

    [Fact]
    public void The_signing_key_can_come_from_a_setting()
    {
        var key = Convert.ToBase64String(new byte[48]);
        Assert.Equal(48, TokenService.KeyFromSetting(key).Length);
        Assert.Throws<InvalidOperationException>(() => TokenService.KeyFromSetting("c2hvcnQ="));     // too short
        Assert.Throws<InvalidOperationException>(() => TokenService.KeyFromSetting("not base64!"));
    }
}
