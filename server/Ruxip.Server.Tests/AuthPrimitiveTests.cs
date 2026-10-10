using AiWindowsHelper.Server;
using AiWindowsHelper.Server.Auth;

namespace AiWindowsHelper.Server.Tests;

/// <summary>
/// The four pieces of the sign-in server where a mistake is a security hole rather
/// than a bug: signed tokens, stored passwords, one-time codes, and the redirect
/// target the browser flow is willing to send a user back to.
///
/// These are tested as units because that is where the guarantees live. The HTTP
/// surface on top of them is exercised separately against a running server.
/// </summary>
public class TokenServiceTests
{
    private static readonly byte[] Key = Enumerable.Range(0, 64).Select(i => (byte)i).ToArray();

    private static TokenService Build(TimeSpan? lifetime = null) =>
        new(Key, lifetime ?? TimeSpan.FromHours(1));

    [Fact]
    public void A_token_it_issued_names_the_user_again()
    {
        var svc = Build();

        Assert.Equal("user-42", svc.Validate(svc.Issue("user-42")));
    }

    [Fact]
    public void Two_tokens_for_the_same_user_are_both_valid()
    {
        // Signing in on a second machine must not invalidate the first.
        var svc = Build();

        var a = svc.Issue("user-42");
        var b = svc.Issue("user-42");

        Assert.Equal("user-42", svc.Validate(a));
        Assert.Equal("user-42", svc.Validate(b));
    }

    [Fact]
    public void An_expired_token_is_refused()
    {
        var token = Build(TimeSpan.FromSeconds(-10)).Issue("user-42");

        Assert.Null(Build().Validate(token));
    }

    [Fact]
    public void A_token_signed_with_another_key_is_refused()
    {
        // This is what stops someone running their own copy of the server and handing
        // out tokens the real one would accept.
        var other = new TokenService(Enumerable.Repeat((byte)9, 64).ToArray(), TimeSpan.FromHours(1));

        Assert.Null(Build().Validate(other.Issue("user-42")));
    }

    [Fact]
    public void A_payload_edited_to_name_another_user_is_refused()
    {
        // The whole point of the signature: the payload is readable, so it must not be
        // trustworthy on its own.
        var svc = Build();
        var token = svc.Issue("user-42");
        var forged = new TokenService(Key, TimeSpan.FromHours(1)).Issue("admin");

        // Keep the real signature, swap in the other payload.
        var mixed = forged[..forged.IndexOf('.')] + token[token.IndexOf('.')..];

        Assert.Null(svc.Validate(mixed));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("nodot")]
    [InlineData(".")]
    [InlineData("payload.")]
    [InlineData(".signature")]
    [InlineData("not!base64.not!base64")]
    [InlineData("YWJj.YWJj")]
    public void A_malformed_token_is_refused_without_throwing(string? token)
    {
        // These arrive from the open internet, so every shape has to come back null
        // rather than as a 500.
        Assert.Null(Build().Validate(token));
    }

    [Fact]
    public void A_user_id_containing_a_bar_still_round_trips()
    {
        // The payload is "id|expiry" and the expiry is read from the LAST bar, so an
        // id with a bar in it must not shift which field is which.
        var svc = Build();

        Assert.Equal("tenant|42", svc.Validate(svc.Issue("tenant|42")));
    }

    [Fact]
    public void A_token_carries_no_readable_secret()
    {
        var token = Build().Issue("user-42");

        Assert.DoesNotContain("=", token);      // base64url, safe in a header or a URL
        Assert.DoesNotContain("+", token);
        Assert.DoesNotContain("/", token);
    }

    [Fact]
    public void The_signing_key_is_created_once_and_reused()
    {
        var path = Path.Combine(Path.GetTempPath(), "aiwh-key-" + Guid.NewGuid().ToString("N"), "key.bin");
        try
        {
            var first = TokenService.LoadOrCreateKey(path);
            var second = TokenService.LoadOrCreateKey(path);

            Assert.True(first.Length >= 32);
            Assert.Equal(first, second);        // a restart does not sign everyone out
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(path)!, recursive: true);
        }
    }

    [Fact]
    public void A_too_short_key_file_is_replaced_rather_than_trusted()
    {
        var dir = Path.Combine(Path.GetTempPath(), "aiwh-key-" + Guid.NewGuid().ToString("N"));
        var path = Path.Combine(dir, "key.bin");
        Directory.CreateDirectory(dir);
        try
        {
            File.WriteAllBytes(path, [1, 2, 3]);        // truncated or tampered with

            Assert.True(TokenService.LoadOrCreateKey(path).Length >= 32);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}

public class UserStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "aiwh-users-" + Guid.NewGuid().ToString("N"));

    private string Path_ => System.IO.Path.Combine(_dir, "users.json");

    public UserStoreTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Fact]
    public void A_new_address_gets_one_record_and_keeps_it()
    {
        var store = new UserStore(Path_);

        var first = store.GetOrCreate("rick@example.com");
        var again = store.GetOrCreate("rick@example.com");

        Assert.Equal(first.Id, again.Id);
    }

    [Fact]
    public void An_address_is_the_same_address_whatever_its_case()
    {
        // Otherwise Rick@ and rick@ become two accounts with two quotas.
        var store = new UserStore(Path_);

        Assert.Equal(
            store.GetOrCreate("rick@example.com").Id,
            store.GetOrCreate("RICK@Example.COM").Id);
    }

    [Fact]
    public void Users_survive_a_restart()
    {
        var id = new UserStore(Path_).GetOrCreate("rick@example.com").Id;

        Assert.Equal(id, new UserStore(Path_).FindByEmail("rick@example.com")?.Id);
    }

    [Fact]
    public void An_unknown_address_is_simply_absent()
    {
        var store = new UserStore(Path_);

        Assert.Null(store.FindByEmail("nobody@example.com"));
        Assert.Null(store.FindById("no-such-id"));
    }

    // ---------- passwords ----------

    [Fact]
    public void A_password_verifies_against_its_own_hash()
    {
        var hash = UserStore.HashPassword("correct horse battery staple");

        Assert.True(UserStore.VerifyPassword("correct horse battery staple", hash));
        Assert.False(UserStore.VerifyPassword("Correct horse battery staple", hash));
    }

    [Fact]
    public void A_stored_password_is_not_the_password()
    {
        var hash = UserStore.HashPassword("hunter2");

        Assert.DoesNotContain("hunter2", hash);
    }

    [Fact]
    public void The_same_password_hashes_differently_every_time()
    {
        // A per-password salt is what stops one leaked table revealing which accounts
        // share a password.
        Assert.NotEqual(UserStore.HashPassword("hunter2"), UserStore.HashPassword("hunter2"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("garbage")]
    [InlineData("a.b.c")]
    [InlineData("1.notbase64.alsonot")]
    public void A_missing_or_corrupt_hash_never_verifies(string? stored)
    {
        // An account with no password must not be loggable-into with an empty one.
        Assert.False(UserStore.VerifyPassword("anything", stored));
        Assert.False(UserStore.VerifyPassword("", stored));
    }

    [Fact]
    public void Setting_a_password_makes_it_usable_after_a_restart()
    {
        var store = new UserStore(Path_);
        store.GetOrCreate("rick@example.com");
        store.SetPassword("rick@example.com", "hunter2");

        var reloaded = new UserStore(Path_).FindByEmail("rick@example.com");

        Assert.True(UserStore.VerifyPassword("hunter2", reloaded!.PasswordHash));
    }

    // ---------- quota ----------

    [Fact]
    public void Usage_adds_up_and_the_gate_shuts_once_the_allowance_is_spent()
    {
        // The contract is check-then-record, not reserve-then-spend: the relay gates on
        // a zero-cost call before talking to the model, then records the real token
        // count afterwards. A model's cost is not knowable in advance, so the last
        // request of the day is allowed to overshoot — what must not happen is another
        // one starting after that.
        var store = new UserStore(Path_);
        var id = store.GetOrCreate("rick@example.com").Id;

        Assert.True(store.TryConsumeQuota(id, 400, 1000, out var after400));
        Assert.Equal(400, after400);

        Assert.True(store.TryConsumeQuota(id, 700, 1000, out var after1100));
        Assert.Equal(1100, after1100);                                  // overshoot recorded

        Assert.False(store.TryConsumeQuota(id, 0, 1000, out _));         // the gate is shut
    }

    [Fact]
    public void The_gate_opens_right_up_to_the_limit()
    {
        var store = new UserStore(Path_);
        var id = store.GetOrCreate("rick@example.com").Id;

        store.TryConsumeQuota(id, 999, 1000, out _);
        Assert.True(store.TryConsumeQuota(id, 0, 1000, out _));          // 999 of 1000: still in

        store.TryConsumeQuota(id, 1, 1000, out _);
        Assert.False(store.TryConsumeQuota(id, 0, 1000, out _));         // 1000 of 1000: done
    }

    [Fact]
    public void A_limit_of_zero_means_no_limit()
    {
        var store = new UserStore(Path_);
        var id = store.GetOrCreate("rick@example.com").Id;

        Assert.True(store.TryConsumeQuota(id, 10_000_000, 0, out _));
        Assert.True(store.TryConsumeQuota(id, 0, 0, out _));
    }

    [Fact]
    public void A_refused_request_does_not_count_against_the_user()
    {
        var store = new UserStore(Path_);
        var id = store.GetOrCreate("rick@example.com").Id;

        store.TryConsumeQuota(id, 1000, 1000, out _);
        store.TryConsumeQuota(id, 50, 1000, out _);           // refused

        Assert.Equal(1000, store.FindById(id)!.TokensUsedToday);
    }

    [Fact]
    public void Yesterdays_usage_does_not_count_against_today()
    {
        var store = new UserStore(Path_);
        var id = store.GetOrCreate("rick@example.com").Id;
        store.TryConsumeQuota(id, 900, 1000, out _);

        // Reach in and age the record, which is what the clock does overnight.
        var user = store.FindById(id)!;
        user.QuotaDay = "1999-01-01";

        Assert.True(store.TryConsumeQuota(id, 900, 1000, out var used));
        Assert.Equal(900, used);
    }

    [Fact]
    public void An_unknown_user_gets_no_quota()
    {
        Assert.False(new UserStore(Path_).TryConsumeQuota("no-such-id", 1, 1000, out _));
    }
}

public class OtpServiceTests
{
    private static OtpService Build(TimeSpan? lifetime = null, int maxAttempts = 5) =>
        new(lifetime ?? TimeSpan.FromMinutes(10), maxAttempts);

    [Fact]
    public void An_issued_code_is_six_digits()
    {
        var code = Build().Issue("rick@example.com");

        Assert.Equal(6, code.Length);
        Assert.True(code.All(char.IsAsciiDigit), $"not all digits: {code}");
    }

    [Fact]
    public void The_right_code_is_accepted()
    {
        var svc = Build();
        var code = svc.Issue("rick@example.com");

        Assert.Equal(OtpService.VerifyResult.Ok, svc.Verify("rick@example.com", code));
    }

    [Fact]
    public void A_code_works_only_once()
    {
        var svc = Build();
        var code = svc.Issue("rick@example.com");

        svc.Verify("rick@example.com", code);

        Assert.Equal(OtpService.VerifyResult.NotFound, svc.Verify("rick@example.com", code));
    }

    [Fact]
    public void A_code_is_matched_whatever_the_case_of_the_address()
    {
        var svc = Build();
        var code = svc.Issue("rick@example.com");

        Assert.Equal(OtpService.VerifyResult.Ok, svc.Verify("RICK@EXAMPLE.COM", code));
    }

    [Fact]
    public void Asking_for_a_second_code_retires_the_first()
    {
        var svc = Build();
        var first = svc.Issue("rick@example.com");
        var second = svc.Issue("rick@example.com");

        Assert.Equal(OtpService.VerifyResult.Wrong, svc.Verify("rick@example.com", first));
        Assert.Equal(OtpService.VerifyResult.Ok, svc.Verify("rick@example.com", second));
    }

    [Fact]
    public void An_address_that_asked_for_nothing_has_nothing_to_verify()
    {
        Assert.Equal(OtpService.VerifyResult.NotFound, Build().Verify("stranger@example.com", "123456"));
    }

    [Fact]
    public void An_expired_code_says_so_rather_than_just_wrong()
    {
        var svc = Build(TimeSpan.FromSeconds(-1));
        var code = svc.Issue("rick@example.com");

        Assert.Equal(OtpService.VerifyResult.Expired, svc.Verify("rick@example.com", code));
    }

    [Fact]
    public void Guessing_runs_out_of_attempts()
    {
        // Six digits is a million options, which is guessable at machine speed. The
        // attempt cap is the only thing making the code safe.
        var svc = Build(maxAttempts: 3);
        svc.Issue("rick@example.com");

        Assert.Equal(OtpService.VerifyResult.Wrong, svc.Verify("rick@example.com", "000001"));
        Assert.Equal(OtpService.VerifyResult.Wrong, svc.Verify("rick@example.com", "000002"));
        Assert.Equal(OtpService.VerifyResult.Wrong, svc.Verify("rick@example.com", "000003"));
        Assert.Equal(OtpService.VerifyResult.TooManyAttempts, svc.Verify("rick@example.com", "000004"));
    }

    [Fact]
    public void Running_out_of_attempts_burns_the_code_even_if_it_is_then_guessed_right()
    {
        var svc = Build(maxAttempts: 2);
        var code = svc.Issue("rick@example.com");

        svc.Verify("rick@example.com", "000001");
        svc.Verify("rick@example.com", "000002");

        // The entry is gone, so the real code no longer helps.
        Assert.NotEqual(OtpService.VerifyResult.Ok, svc.Verify("rick@example.com", code));
    }

    [Fact]
    public void One_address_running_out_does_not_lock_another_out()
    {
        var svc = Build(maxAttempts: 1);
        svc.Issue("rick@example.com");
        var other = svc.Issue("sam@example.com");

        svc.Verify("rick@example.com", "000001");

        Assert.Equal(OtpService.VerifyResult.Ok, svc.Verify("sam@example.com", other));
    }

    [Fact]
    public void Sweeping_drops_the_expired_and_keeps_the_live()
    {
        var expired = Build(TimeSpan.FromSeconds(-1));
        expired.Issue("old@example.com");
        expired.Sweep();
        Assert.Equal(OtpService.VerifyResult.NotFound, expired.Verify("old@example.com", "123456"));

        var live = Build();
        var code = live.Issue("new@example.com");
        live.Sweep();
        Assert.Equal(OtpService.VerifyResult.Ok, live.Verify("new@example.com", code));
    }

    [Fact]
    public void Issued_codes_are_not_all_the_same()
    {
        // A fixed or weakly-seeded code would make the whole flow decorative.
        var svc = Build();
        var seen = new HashSet<string>();

        for (var i = 0; i < 50; i++) seen.Add(svc.Issue($"user{i}@example.com"));

        Assert.True(seen.Count > 40, $"only {seen.Count} distinct codes in 50");
    }
}

public class BrowserFlowTests
{
    [Fact]
    public void A_code_is_redeemed_once_with_the_matching_state()
    {
        var flow = new BrowserFlow(TimeSpan.FromMinutes(5));
        var code = flow.IssueCode("user-42", "state-abc");

        Assert.Equal("user-42", flow.RedeemCode(code, "state-abc"));
        Assert.Null(flow.RedeemCode(code, "state-abc"));        // single use
    }

    [Fact]
    public void The_wrong_state_does_not_burn_the_code()
    {
        // The bug this guards: rejecting a mismatched state after already removing the
        // code meant one stray request killed a sign-in that was about to succeed.
        var flow = new BrowserFlow(TimeSpan.FromMinutes(5));
        var code = flow.IssueCode("user-42", "state-abc");

        Assert.Null(flow.RedeemCode(code, "state-wrong"));
        Assert.Equal("user-42", flow.RedeemCode(code, "state-abc"));
    }

    [Fact]
    public void An_expired_code_is_refused()
    {
        var flow = new BrowserFlow(TimeSpan.FromSeconds(-1));

        Assert.Null(flow.RedeemCode(flow.IssueCode("user-42", "s"), "s"));
    }

    [Theory]
    [InlineData(null, "s")]
    [InlineData("", "s")]
    [InlineData("no-such-code", "s")]
    [InlineData("no-such-code", null)]
    public void A_missing_or_unknown_code_is_refused(string? code, string? state)
    {
        Assert.Null(new BrowserFlow(TimeSpan.FromMinutes(5)).RedeemCode(code, state));
    }

    [Fact]
    public void Sweeping_removes_codes_nobody_came_back_for()
    {
        var flow = new BrowserFlow(TimeSpan.FromSeconds(-1));
        var code = flow.IssueCode("user-42", "s");

        flow.Sweep();

        Assert.Null(flow.RedeemCode(code, "s"));
    }

    // ---------- the redirect check ----------

    [Theory]
    [InlineData("http://127.0.0.1:5000/callback")]
    [InlineData("http://127.0.0.1:65535/")]
    [InlineData("http://localhost:5000/callback")]
    [InlineData("http://[::1]:5000/callback")]
    public void A_loopback_redirect_is_allowed(string uri)
    {
        Assert.True(BrowserFlow.IsLoopbackRedirect(uri));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not a uri")]
    [InlineData("http://evil.example.com/callback")]                 // somewhere else entirely
    [InlineData("https://127.0.0.1/callback")]                       // wrong scheme
    [InlineData("http://127.0.0.1.evil.example.com/callback")]        // prefix trick
    [InlineData("http://127.0.0.1@evil.example.com/callback")]        // userinfo trick
    [InlineData("javascript:alert(1)")]
    [InlineData("file:///C:/Windows/System32/calc.exe")]
    [InlineData("//127.0.0.1/callback")]
    public void Anything_that_is_not_loopback_is_refused(string? uri)
    {
        // This check is the whole defence against an open redirect: the server will
        // send a signed code to whatever address it accepts here.
        Assert.False(BrowserFlow.IsLoopbackRedirect(uri));
    }
}

public class RateLimiterTests
{
    [Fact]
    public void Requests_are_allowed_up_to_the_limit_then_refused()
    {
        var limiter = new RateLimiter();
        var period = TimeSpan.FromMinutes(1);

        for (var i = 0; i < 5; i++)
            Assert.True(limiter.Allow("1.2.3.4", 5, period), $"request {i + 1} should be allowed");

        Assert.False(limiter.Allow("1.2.3.4", 5, period));
    }

    [Fact]
    public void One_caller_hitting_the_limit_does_not_block_another()
    {
        var limiter = new RateLimiter();
        var period = TimeSpan.FromMinutes(1);

        for (var i = 0; i < 5; i++) limiter.Allow("1.2.3.4", 5, period);

        Assert.True(limiter.Allow("5.6.7.8", 5, period));
    }

    [Fact]
    public async Task The_window_moves_on()
    {
        var limiter = new RateLimiter();
        var period = TimeSpan.FromMilliseconds(150);

        Assert.True(limiter.Allow("1.2.3.4", 1, period));
        Assert.False(limiter.Allow("1.2.3.4", 1, period));

        await Task.Delay(250);

        Assert.True(limiter.Allow("1.2.3.4", 1, period));
    }

    [Fact]
    public void Sweeping_forgets_callers_it_has_not_heard_from()
    {
        var limiter = new RateLimiter();
        limiter.Allow("1.2.3.4", 1, TimeSpan.FromMilliseconds(1));

        limiter.Sweep(TimeSpan.Zero);

        Assert.True(limiter.Allow("1.2.3.4", 1, TimeSpan.FromMinutes(1)));
    }
}
