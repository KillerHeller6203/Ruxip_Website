using System.Text.Json;
using System.Text.Json.Nodes;
using AiWindowsHelper.Core.Planning;
using AiWindowsHelper.Server;
using AiWindowsHelper.Server.Auth;
using AiWindowsHelper.Server.Support;

// ---------------------------------------------------------------------------
//  Ruxip — hosted service
//
//  Two jobs: sign people in, and relay their requests to an LLM using the API key
//  that lives here instead of inside a downloadable .exe.
//
//  Run it:   dotnet run --project src/AiWindowsHelper.Server
//  Then set ProxyUrl in the desktop app's appsettings.json to the address it prints.
// ---------------------------------------------------------------------------

var builder = WebApplication.CreateBuilder(args);

var options = builder.Configuration.GetSection("Server").Get<ServerOptions>() ?? new ServerOptions();
builder.Services.AddSingleton(options);

var emailOptions = builder.Configuration.GetSection("Email").Get<EmailOptions>() ?? new EmailOptions();
emailOptions.ServiceName = options.ServiceName;
builder.Services.AddSingleton(emailOptions);

Directory.CreateDirectory(options.DataDirectory);

builder.Services.AddSingleton(new UserStore(Path.Combine(options.DataDirectory, "users.json")));
builder.Services.AddSingleton(new TokenService(
    TokenService.LoadOrCreateKey(Path.Combine(options.DataDirectory, "signing.key")),
    TimeSpan.FromDays(options.TokenLifetimeDays)));
builder.Services.AddSingleton(new OtpService(TimeSpan.FromMinutes(10)));
builder.Services.AddSingleton(new BrowserFlow(TimeSpan.FromMinutes(5)));
builder.Services.AddSingleton<RateLimiter>();

// Help → "Send us a message": tickets, and the admin page you answer them from.
var supportOptions = builder.Configuration.GetSection("Support").Get<SupportOptions>() ?? new SupportOptions();
builder.Services.AddSingleton(supportOptions);
builder.Services.AddSingleton(new SupportStore(Path.Combine(options.DataDirectory, "support.json")));
builder.Services.AddSingleton(new CrashLog(Path.Combine(options.DataDirectory, "crashes.jsonl")));

// Without SMTP configured, codes go to the log so the flow can be exercised locally.
// That is a development convenience and nothing more — see the guard below.
if (emailOptions.IsConfigured)
    builder.Services.AddSingleton<IEmailSender, SmtpEmailSender>();
else
    builder.Services.AddSingleton<IEmailSender, ConsoleEmailSender>();

// Lazy on purpose: see the remarks on PlanRelay. Constructing this at injection
// time turns a missing API key into a 500 on every request, auth check included.
builder.Services.AddSingleton(_ => new Lazy<ILlmProvider>(() =>
    options.Provider.Equals("openai", StringComparison.OrdinalIgnoreCase)
        ? new OpenAiProvider(options.OpenAiApiKey, options.OpenAiModel)
        : new AnthropicProvider(options.AnthropicApiKey, options.AnthropicModel)));

builder.Services.AddSingleton<PlanRelay>();

// Pro: Razorpay orders, and the account endpoints the website uses.
var billingOptions = builder.Configuration.GetSection("Billing").Get<AiWindowsHelper.Server.Billing.BillingOptions>() ?? new();
builder.Services.AddSingleton(billingOptions);
builder.Services.AddSingleton(new AiWindowsHelper.Server.Billing.OrderStore(Path.Combine(options.DataDirectory, "orders.json")));
builder.Services.AddHttpClient<AiWindowsHelper.Server.Billing.Razorpay>();

var app = builder.Build();

// A server that prints sign-in codes to its log must never face the internet.
if (!app.Environment.IsDevelopment() && !emailOptions.IsConfigured)
{
    app.Logger.LogCritical(
        "Email is not configured, so sign-in codes would be written to the log. " +
        "Configure the Email section before running outside Development.");
    return 1;
}

// Housekeeping: expired codes and stale rate-limit windows.
var sweeper = new Timer(_ =>
{
    app.Services.GetRequiredService<OtpService>().Sweep();
    app.Services.GetRequiredService<BrowserFlow>().Sweep();
    app.Services.GetRequiredService<RateLimiter>().Sweep(TimeSpan.FromHours(1));
}, null, TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(5));
app.Lifetime.ApplicationStopping.Register(() => sweeper.Dispose());

// ---------------------------------------------------------------------------
//  Health and capabilities
// ---------------------------------------------------------------------------

app.MapGet("/health", () => Results.Ok(new { ok = true }));

app.MapSupport();
app.MapAccount();

// Today's allowance, for the app's Usage page.
app.MapGet("/v1/usage", (HttpRequest req, TokenService tokens, UserStore users, ServerOptions o) =>
{
    var userId = tokens.Validate(BearerToken(req));
    if (userId is null) return Error(401, "Sign in again.");
    users.TryConsumeQuota(userId, 0, 0, out var usedToday);   // 0 tokens: only reads (and rolls the day over)
    var me = users.FindById(userId);
    return Results.Ok(new { usedToday, dailyLimit = me is null ? o.DailyTokenLimit : DailyLimitFor(me, o), resetsAtUtc = DateTime.UtcNow.Date.AddDays(1) });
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
    var address = (form["email"].ToString() ?? "").Trim();

    if (!BrowserFlow.IsLoopbackRedirect(redirectUri) || string.IsNullOrWhiteSpace(state))
        return Html(BrowserFlow.ErrorPage(o.ServiceName, "That sign-in link is not valid."), 400);

    if (!LooksLikeEmail(address))
        return Html(BrowserFlow.EmailPage(o.ServiceName, redirectUri!, state!, "Enter a valid email address."), 400);

    if (!limiter.Allow($"otp:{address}", 5, TimeSpan.FromMinutes(15)) ||
        !limiter.Allow($"otp-ip:{ClientIp(req)}", 20, TimeSpan.FromMinutes(15)))
        return Html(BrowserFlow.EmailPage(o.ServiceName, redirectUri!, state!,
            "Too many codes requested. Wait a few minutes."), 429);

    var code = otp.Issue(address);
    await email.SendCodeAsync(address, code);

    // Only ever shown when email is unconfigured, which is Development-only.
    var devCode = email.IsConfigured ? null : code;
    return Html(BrowserFlow.CodePage(o.ServiceName, address, redirectUri!, state!, null, devCode));
});

app.MapPost("/v1/auth/browser/verify", async (
    HttpRequest req, ServerOptions o, OtpService otp, UserStore users, BrowserFlow flow, RateLimiter limiter) =>
{
    var form = await req.ReadFormAsync();
    string? redirectUri = form["redirect_uri"];
    string? state = form["state"];
    var address = (form["email"].ToString() ?? "").Trim();
    var code = (form["code"].ToString() ?? "").Trim();

    if (!BrowserFlow.IsLoopbackRedirect(redirectUri) || string.IsNullOrWhiteSpace(state))
        return Html(BrowserFlow.ErrorPage(o.ServiceName, "That sign-in link is not valid."), 400);

    if (!limiter.Allow($"verify-ip:{ClientIp(req)}", 30, TimeSpan.FromMinutes(15)))
        return Html(BrowserFlow.ErrorPage(o.ServiceName, "Too many attempts. Try again shortly."), 429);

    var result = otp.Verify(address, code);
    if (result != OtpService.VerifyResult.Ok)
        return Html(BrowserFlow.CodePage(o.ServiceName, address, redirectUri!, state!, Describe(result)), 400);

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
    var address = (Str(body, "email") ?? "").Trim();

    if (!LooksLikeEmail(address)) return Error(400, "Enter a valid email address.");

    if (!limiter.Allow($"otp:{address}", 5, TimeSpan.FromMinutes(15)) ||
        !limiter.Allow($"otp-ip:{ClientIp(req)}", 20, TimeSpan.FromMinutes(15)))
        return Error(429, "Too many codes requested. Wait a few minutes.");

    await email.SendCodeAsync(address, otp.Issue(address));

    // Always the same answer, whether or not an account exists, so this endpoint
    // cannot be used to find out who has signed up.
    return Results.Ok(new { sent = true });
});

app.MapPost("/v1/auth/email/verify", async (
    HttpRequest req, OtpService otp, UserStore users, TokenService tokens, RateLimiter limiter) =>
{
    var body = await ReadJsonAsync(req);
    var address = (Str(body, "email") ?? "").Trim();
    var code = (Str(body, "code") ?? "").Trim();

    if (!limiter.Allow($"verify-ip:{ClientIp(req)}", 30, TimeSpan.FromMinutes(15)))
        return Error(429, "Too many attempts. Try again shortly.");

    var result = otp.Verify(address, code);
    if (result != OtpService.VerifyResult.Ok) return Error(401, Describe(result));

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
    var address = (Str(body, "email") ?? "").Trim();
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

// ---------------------------------------------------------------------------
//  The relay
// ---------------------------------------------------------------------------

app.MapPost("/v1/plan", async (
    HttpRequest req, TokenService tokens, UserStore users, ServerOptions o,
    PlanRelay relay, RateLimiter limiter, ILogger<Program> log, CancellationToken ct) =>
{
    var userId = tokens.Validate(BearerToken(req));
    if (userId is null) return Error(401, "Sign in again.");

    var user = users.FindById(userId);
    if (user is null || user.Blocked) return Error(403, "This account is not active.");

    if (!limiter.Allow($"plan:{userId}", 60, TimeSpan.FromMinutes(1)))
        return Error(429, "You're going too fast. Wait a moment.");

    var limit = DailyLimitFor(user, o);
    if (!users.TryConsumeQuota(userId, 0, limit, out var usedToday))
        return Error(402, $"You've used your allowance for today ({limit:N0} tokens). It resets at midnight UTC." +
                          (user.IsPro(DateTimeOffset.UtcNow) ? "" : " Pro has ten times more."));

    // A screenshot is about 5 MB of base64 at most; anything far bigger is not a real chat.
    if (req.ContentLength is > PlanRelay.MaxBodyBytes) return Error(413, "That request is too big.");

    JsonElement body;
    try { body = await JsonSerializer.DeserializeAsync<JsonElement>(req.Body, cancellationToken: ct); }
    catch (JsonException) { return Error(400, "The request was not valid JSON."); }

    // The provider bills before we learn the real count, so a request that clearly can't fit in
    // what is left today is refused up front instead of going over the allowance.
    if (limit > 0 && usedToday + PlanRelay.EstimateTokens(body) > limit)
        return Error(402, $"This conversation is too long for what's left of today's allowance ({Math.Max(0, limit - usedToday):N0} tokens). Start a new chat, or try again after midnight UTC.");

    try
    {
        var result = await relay.CompleteAsync(body, ct);
        users.TryConsumeQuota(userId, result.EstimatedTokens, limit, out usedToday);

        var remaining = limit > 0 ? limit - usedToday : int.MaxValue;
        var quota = limit > 0 && remaining < limit / 5
            ? $"About {Math.Max(0, remaining):N0} of today's {limit:N0} tokens left"
            : null;

        return Results.Json(PlanRelay.ToJson(result, quota));
    }
    catch (ArgumentException ex)
    {
        return Error(400, ex.Message);
    }
    catch (LlmUnavailableException ex)
    {
        // Our provider problem, not the user's. Never echo the reason: it can contain
        // billing state and key fragments.
        log.LogError(ex, "Upstream provider unavailable");
        return Error(503, "The assistant is unavailable right now. Try again shortly.");
    }
    catch (HttpRequestException ex)
    {
        log.LogWarning(ex, "Upstream provider error");
        return Error(503, "The assistant is busy. Try again in a moment.");
    }
});

var hasRelayKey = options.Provider.Equals("openai", StringComparison.OrdinalIgnoreCase)
    ? !string.IsNullOrWhiteSpace(options.OpenAiApiKey)
    : !string.IsNullOrWhiteSpace(options.AnthropicApiKey);

if (!hasRelayKey)
    app.Logger.LogWarning(
        "No {Provider} API key is configured, so /v1/plan will answer 503. Sign-in still works.",
        options.Provider);

app.Logger.LogInformation(
    "{Service} ready. Password sign-in {Password}. Email {Email}. Daily limit {Limit:N0} tokens.",
    options.ServiceName,
    options.EnablePasswordLogin ? "enabled" : "disabled",
    emailOptions.IsConfigured ? "configured" : "NOT configured (codes go to this log)",
    options.DailyTokenLimit);

app.Run();
return 0;

// ---------------------------------------------------------------------------
//  Helpers
// ---------------------------------------------------------------------------

static IResult Html(string html, int status = 200) =>
    Results.Content(html, "text/html; charset=utf-8", System.Text.Encoding.UTF8, status);

static IResult Error(int status, string message) =>
    Results.Json(new { error = new { message } }, statusCode: status);

static async Task<JsonElement> ReadJsonAsync(HttpRequest req)
{
    try { return await JsonSerializer.DeserializeAsync<JsonElement>(req.Body); }
    catch (JsonException) { return default; }
}

static string? Str(JsonElement el, string name) =>
    el.ValueKind == JsonValueKind.Object && el.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String
        ? v.GetString()
        : null;

static string? BearerToken(HttpRequest req)
{
    var header = req.Headers.Authorization.ToString();
    return header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? header[7..].Trim() : null;
}

static string ClientIp(HttpRequest req) => req.HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

static bool LooksLikeEmail(string? s)
{
    if (string.IsNullOrWhiteSpace(s)) return false;
    var at = s.IndexOf('@');
    return at > 0 && at < s.Length - 1 && s.IndexOf('.', at) > at + 1 && !s.Contains(' ');
}

static string Describe(OtpService.VerifyResult result) => result switch
{
    OtpService.VerifyResult.Expired => "That code has expired. Ask for a new one.",
    OtpService.VerifyResult.TooManyAttempts => "Too many wrong attempts. Ask for a new code.",
    OtpService.VerifyResult.NotFound => "Ask for a code first.",
    _ => "That code is not right.",
};

static int DailyLimitFor(UserRecord user, ServerOptions o) =>
    user.IsPro(DateTimeOffset.UtcNow) ? o.ProDailyTokenLimit : o.DailyTokenLimit;

static string PlanName(UserRecord user) => user.IsPro(DateTimeOffset.UtcNow) ? "pro" : "free";

/// <summary>Named so WebApplicationFactory and ILogger&lt;Program&gt; have something to bind to.</summary>
public partial class Program;
