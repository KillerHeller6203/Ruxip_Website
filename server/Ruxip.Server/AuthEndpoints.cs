using Ruxip.Server.Auth;
using static Ruxip.Server.Http;

namespace Ruxip.Server;

/// <summary>Sign-in in all its forms, and today's allowance.</summary>
public static class AuthEndpoints
{
    /// <summary>The trial account's identity for a device: a hash, never the key itself, on a domain no mail reaches.</summary>
    public static string TrialEmail(string device) =>
        "trial-" + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(device)))[..32].ToLowerInvariant() + "@trial.invalid";

    /// <summary>Code checks per email address per hour, right or wrong, from anywhere.</summary>
    public const int MaxCodeTriesPerHour = 10;

    public static void MapAuth(this WebApplication app)
    {
    // Today's allowance, for the app's Usage page.
    app.MapGet("/v1/usage", (HttpRequest req, TokenService tokens, UserStore users, ServerOptions o) =>
    {
        var userId = tokens.Validate(BearerToken(req));
        if (userId is null || users.FindById(userId) is null) return Error(401, "Sign in again.");
        var v = AccountEndpoints.CreditsView(users, userId, o, DateTimeOffset.UtcNow);
        return Results.Ok(new
        {
            v.dailyCredits,
            v.dailyCreditsUsed,
            v.credits,
            v.creditsExpireAt,
            resetsAtUtc = DateTime.UtcNow.Date.AddDays(1),
        });
    });

    // Try before signing up: a trial account for this PC (the app's random support key), with
    // Server:TrialRequests requests. New trials are limited per address and per day, so they
    // can't be farmed for free AI; the same PC always gets its same trial back.
    app.MapPost("/v1/auth/trial", async (HttpRequest req, ServerOptions o, UserStore users, TokenService tokens, RateLimiter limiter, Support.MetricsStore metrics) =>
    {
        if (o.TrialRequests <= 0) return Error(404, "Trying Ruxip without an account is switched off. Sign in to start.");
        var device = Str(await ReadJsonAsync(req), "device") ?? "";
        if (device.Length is < 16 or > 200) return Error(400, "This copy of Ruxip has no device key.");

        var email = TrialEmail(device);
        var user = users.FindByEmail(email);
        if (user is null)
        {
            if (!limiter.Allow($"trial-ip:{ClientIp(req)}", o.TrialsPerIpPerDay, TimeSpan.FromDays(1)) ||
                !limiter.Allow("trial-all", o.TrialsPerDay, TimeSpan.FromDays(1)))
                return Error(429, "Too many new tries from here today. Sign in instead: it's free.");
            user = users.GetOrCreate(email);
            users.Update(user.Id, u => u.IsTrial = true);
            metrics.Change(m => m.TrialsStarted++);
        }
        if (user.Blocked) return Error(403, "This account is not active.");

        var left = Math.Max(0, o.TrialRequests - user.TrialRequests);
        if (left == 0) return Error(402, TrialOverMessage, TrialOverCode);
        return Results.Ok(new { token = tokens.Issue(user.Id), left, total = o.TrialRequests });
    });

    // Every PC and the website have to sign in again (a lost laptop, a shared password).
    app.MapPost("/v1/auth/signout-everywhere", (HttpRequest req, TokenService tokens, UserStore users) =>
    {
        var userId = tokens.Validate(BearerToken(req));
        if (userId is null) return Error(401, "Sign in again.");
        users.SignOutEverywhere(userId, DateTimeOffset.UtcNow);
        return Results.Ok(new { signedOut = true });
    });

    app.MapGet("/v1/auth/capabilities", (ServerOptions o) => Results.Ok(new
    {
        browser = true,
        emailCode = true,
        password = o.EnablePasswordLogin,
        serviceName = o.ServiceName,
    }));

    // ---------------------------------------------------------------------------
    //  Browser sign-in
    // ---------------------------------------------------------------------------

    app.MapGet("/v1/auth/browser/start", (HttpRequest req, ServerOptions o) =>
    {
        string? redirectUri = req.Query["redirect_uri"];
        string? state = req.Query["state"];

        // Loopback only. Skipping this turns the endpoint into an open redirect that
        // hands sign-in codes to whoever asks.
        if (!BrowserFlow.IsLoopbackRedirect(redirectUri))
            return Html(BrowserFlow.ErrorPage(o.ServiceName, "That sign-in link is not valid."), 400);

        if (string.IsNullOrWhiteSpace(state))
            return Html(BrowserFlow.ErrorPage(o.ServiceName, "That sign-in link is incomplete."), 400);

        // With a website, sign-in happens there (same look as the rest of Ruxip); it hands the
        // code back through /v1/auth/browser/approve below.
        if (o.WebsiteUrl.Length > 0)
            return Results.Redirect($"{o.WebsiteUrl.TrimEnd('/')}/signin/app?redirect_uri={Uri.EscapeDataString(redirectUri!)}&state={Uri.EscapeDataString(state)}");

        return Html(BrowserFlow.EmailPage(o.ServiceName, redirectUri!, state));
    });

    app.MapPost("/v1/auth/browser/submit", async (
        HttpRequest req, ServerOptions o, OtpService otp, IEmailSender email, RateLimiter limiter) =>
    {
        var form = await req.ReadFormAsync();
        string? redirectUri = form["redirect_uri"];
        string? state = form["state"];
        var address = NormalizeEmail(form["email"].ToString()) ?? "";

        if (!BrowserFlow.IsLoopbackRedirect(redirectUri) || string.IsNullOrWhiteSpace(state))
            return Html(BrowserFlow.ErrorPage(o.ServiceName, "That sign-in link is not valid."), 400);

        if (address.Length == 0)
            return Html(BrowserFlow.EmailPage(o.ServiceName, redirectUri!, state!, "Enter a valid email address."), 400);

        if (!limiter.Allow($"otp:{address}", 5, TimeSpan.FromMinutes(15)) ||
            !limiter.Allow($"otp-ip:{ClientIp(req)}", 20, TimeSpan.FromMinutes(15)))
            return Html(BrowserFlow.EmailPage(o.ServiceName, redirectUri!, state!,
                "Too many codes requested. Wait a few minutes."), 429);

        var code = otp.Issue(address);
        try { await email.SendCodeAsync(address, code); }
        catch (Exception ex) when (ex is InvalidOperationException or FormatException)
        {
            return Html(BrowserFlow.EmailPage(o.ServiceName, redirectUri!, state!,
                "The code could not be emailed. Try again shortly."), 503);
        }

        // Only ever shown when email is unconfigured, which is Development-only.
        var devCode = email.IsConfigured ? null : code;
        return Html(BrowserFlow.CodePage(o.ServiceName, address, redirectUri!, state!, null, devCode));
    });

    app.MapPost("/v1/auth/browser/verify", async (
        HttpRequest req, ServerOptions o, OtpService otp, UserStore users, BrowserFlow flow, RateLimiter limiter, Support.MetricsStore metrics) =>
    {
        var form = await req.ReadFormAsync();
        string? redirectUri = form["redirect_uri"];
        string? state = form["state"];
        var address = NormalizeEmail(form["email"].ToString()) ?? "";
        var code = (form["code"].ToString() ?? "").Trim();

        if (!BrowserFlow.IsLoopbackRedirect(redirectUri) || string.IsNullOrWhiteSpace(state))
            return Html(BrowserFlow.ErrorPage(o.ServiceName, "That sign-in link is not valid."), 400);

        // Per address too: a new IP per guess must not get round the cap. Five codes an hour with
        // five tries each would otherwise allow hundreds of guesses a day at one account.
        if (!limiter.Allow($"verify-ip:{ClientIp(req)}", 30, TimeSpan.FromMinutes(15)) ||
            !limiter.Allow($"verify:{address}", MaxCodeTriesPerHour, TimeSpan.FromHours(1)))
            return Html(BrowserFlow.ErrorPage(o.ServiceName, "Too many attempts. Try again shortly."), 429);

        var result = otp.Verify(address, code);
        if (result != OtpService.VerifyResult.Ok)
            return Html(BrowserFlow.CodePage(o.ServiceName, address, redirectUri!, state!, Describe(result)), 400);

        if (users.FindByEmail(address) is null) metrics.Change(m => m.SignUps++);
        var user = users.GetOrCreate(address);
        if (user.Blocked)
            return Html(BrowserFlow.ErrorPage(o.ServiceName, "This account is not active."), 403);

        // Hand the app a one-time code on the loopback URL; the token itself is fetched
        // over POST so it never appears in a URL, a browser history or a server log.
        var authCode = flow.IssueCode(user.Id, state!);
        var separator = redirectUri!.Contains('?') ? "&" : "?";

        return Results.Redirect(
            $"{redirectUri}{separator}code={Uri.EscapeDataString(authCode)}&state={Uri.EscapeDataString(state!)}");
    });

    app.MapPost("/v1/auth/browser/exchange", async (
        HttpRequest req, BrowserFlow flow, TokenService tokens, UserStore users, RateLimiter limiter) =>
    {
        if (!limiter.Allow($"exchange-ip:{ClientIp(req)}", 30, TimeSpan.FromMinutes(15)))
            return Error(429, "Too many attempts. Try again shortly.");

        var body = await ReadJsonAsync(req);
        var userId = flow.RedeemCode(Str(body, "code"), Str(body, "state"));

        if (userId is null) return Error(401, "That sign-in code is not valid any more.");

        var user = users.FindById(userId);
        if (user is null || user.Blocked) return Error(403, "This account is not active.");

        return Results.Ok(new { token = tokens.Issue(user.Id), email = user.Email, plan = PlanName(user) });
    });

    // ---------------------------------------------------------------------------
    //  Email-code sign-in (the same thing, driven from inside the app)
    // ---------------------------------------------------------------------------

    app.MapPost("/v1/auth/email/start", async (
        HttpRequest req, OtpService otp, IEmailSender email, RateLimiter limiter) =>
    {
        var body = await ReadJsonAsync(req);
        var address = NormalizeEmail(Str(body, "email")) ?? "";

        if (address.Length == 0) return Error(400, "Enter a valid email address.");

        if (!limiter.Allow($"otp:{address}", 5, TimeSpan.FromMinutes(15)) ||
            !limiter.Allow($"otp-ip:{ClientIp(req)}", 20, TimeSpan.FromMinutes(15)))
            return Error(429, "Too many codes requested. Wait a few minutes.");

        try { await email.SendCodeAsync(address, otp.Issue(address)); }
        catch (Exception ex) when (ex is InvalidOperationException or FormatException)
        {
            return Error(503, "The code could not be emailed. Try again shortly.");
        }

        // Always the same answer, whether or not an account exists, so this endpoint
        // cannot be used to find out who has signed up.
        return Results.Ok(new { sent = true });
    });

    app.MapPost("/v1/auth/email/verify", async (
        HttpRequest req, OtpService otp, UserStore users, TokenService tokens, RateLimiter limiter, Support.MetricsStore metrics) =>
    {
        var body = await ReadJsonAsync(req);
        var address = NormalizeEmail(Str(body, "email")) ?? "";
        var code = (Str(body, "code") ?? "").Trim();

        if (!limiter.Allow($"verify-ip:{ClientIp(req)}", 30, TimeSpan.FromMinutes(15)) ||
            !limiter.Allow($"verify:{address}", MaxCodeTriesPerHour, TimeSpan.FromHours(1)))
            return Error(429, "Too many attempts. Try again shortly.");

        var result = otp.Verify(address, code);
        if (result != OtpService.VerifyResult.Ok) return Error(401, Describe(result));

        if (users.FindByEmail(address) is null) metrics.Change(m => m.SignUps++);
        var user = users.GetOrCreate(address);
        if (user.Blocked) return Error(403, "This account is not active.");

        return Results.Ok(new { token = tokens.Issue(user.Id), email = user.Email, plan = PlanName(user) });
    });

    // ---------------------------------------------------------------------------
    //  Password sign-in (off unless switched on)
    // ---------------------------------------------------------------------------

    app.MapPost("/v1/auth/password", async (
        HttpRequest req, ServerOptions o, UserStore users, TokenService tokens, RateLimiter limiter) =>
    {
        if (!o.EnablePasswordLogin) return Error(404, "Password sign-in is not enabled.");

        var body = await ReadJsonAsync(req);
        var address = NormalizeEmail(Str(body, "email")) ?? "";
        var password = Str(body, "password") ?? "";

        // Tighter than the code endpoints: this one is worth brute-forcing.
        if (!limiter.Allow($"pw:{address}", 5, TimeSpan.FromMinutes(15)) ||
            !limiter.Allow($"pw-ip:{ClientIp(req)}", 20, TimeSpan.FromMinutes(15)))
            return Error(429, "Too many attempts. Wait a few minutes.");

        var user = users.FindByEmail(address);

        // One message and one code path for "no such user" and "wrong password", so the
        // endpoint cannot be used to discover which addresses are registered.
        if (user is null || !UserStore.VerifyPassword(password, user.PasswordHash))
            return Error(401, "That email and password do not match.");

        if (user.Blocked) return Error(403, "This account is not active.");

        return Results.Ok(new { token = tokens.Issue(user.Id), email = user.Email, plan = PlanName(user) });
    });
    }
}
