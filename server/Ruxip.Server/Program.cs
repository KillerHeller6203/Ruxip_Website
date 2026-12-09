using System.Text.Json;
using System.Text.Json.Nodes;
using AiWindowsHelper.Core.Planning;
using Ruxip.Server;
using Ruxip.Server.Auth;
using Ruxip.Server.Persistence;
using Ruxip.Server.Support;

// ---------------------------------------------------------------------------
//  Ruxip — hosted service
//
//  Two jobs: sign people in, and relay their requests to an LLM using the API key
//  that lives here instead of inside a downloadable .exe.
//
//  Run it:   dotnet run --project server/Ruxip.Server
//  Then set ProxyUrl in the desktop app's appsettings.json to the address it prints.
// ---------------------------------------------------------------------------

var builder = WebApplication.CreateBuilder(args);

var options = builder.Configuration.GetSection("Server").Get<ServerOptions>() ?? new ServerOptions();
builder.Services.AddSingleton(options);

var emailOptions = builder.Configuration.GetSection("Email").Get<EmailOptions>() ?? new EmailOptions();
emailOptions.ServiceName = options.ServiceName;
builder.Services.AddSingleton(emailOptions);

Directory.CreateDirectory(options.DataDirectory);

var storage = new Storage(options);
builder.Services.AddSingleton(storage);
var userStore = new UserStore(storage.For<UserRecord>("users", u => u.Id));
builder.Services.AddSingleton(userStore);
builder.Services.AddSingleton(new TokenService(
    options.SigningKey.Length > 0
        ? TokenService.KeyFromSetting(options.SigningKey)
        : TokenService.LoadOrCreateKey(Path.Combine(options.DataDirectory, "signing.key")),
    TimeSpan.FromDays(options.TokenLifetimeDays))
{
    // "Sign out everywhere" (POST /v1/auth/signout-everywhere) is checked wherever a token is.
    SignedOutAt = id => userStore.FindById(id)?.SignedOutAt,
});
builder.Services.AddSingleton(new OtpService(TimeSpan.FromMinutes(10)));
builder.Services.AddSingleton(new BrowserFlow(TimeSpan.FromMinutes(5)));
builder.Services.AddSingleton<RateLimiter>();

// Help → "Send us a message": tickets, and the admin page you answer them from.
var supportOptions = builder.Configuration.GetSection("Support").Get<SupportOptions>() ?? new SupportOptions();
builder.Services.AddSingleton(supportOptions);
builder.Services.AddSingleton(new SupportStore(storage.For<SupportTicket>("support", t => t.Id)));
builder.Services.AddSingleton(new MetricsStore(storage.For<DailyMetrics>("metrics", d => d.Day)));
builder.Services.AddSingleton(new CrashLog(Path.Combine(options.DataDirectory, "crashes.jsonl")));

// Without SMTP configured, codes go to the log so the flow can be exercised locally.
// That is a development convenience and nothing more — see the guard below.
if (emailOptions.IsConfigured && emailOptions.UsesResendApi)
{
    builder.Services.AddHttpClient<ResendEmailSender>(c => c.Timeout = TimeSpan.FromSeconds(15));
    builder.Services.AddSingleton<IEmailSender>(sp => sp.GetRequiredService<ResendEmailSender>());
}
else if (emailOptions.IsConfigured)
    builder.Services.AddSingleton<IEmailSender, SmtpEmailSender>();
else
    builder.Services.AddSingleton<IEmailSender, ConsoleEmailSender>();

// Lazy on purpose: see the remarks on PlanRelay. Constructing this at injection
// time turns a missing API key into a 500 on every request, auth check included.
builder.Services.AddSingleton(_ => new Lazy<ILlmProvider>(() => LlmChain.Build(options)));
builder.Services.AddSingleton(_ => new SimpleLlm(new Lazy<ILlmProvider?>(() => LlmChain.BuildSimple(options))));

builder.Services.AddSingleton<PlanRelay>();

// Pro: Razorpay orders, and the account endpoints the website uses.
var billingOptions = builder.Configuration.GetSection("Billing").Get<Ruxip.Server.Billing.BillingOptions>() ?? new();
builder.Services.AddSingleton(billingOptions);
builder.Services.AddSingleton(new Ruxip.Server.Billing.OrderStore(storage.For<Ruxip.Server.Billing.OrderRecord>("orders", o => o.OrderId)));
builder.Services.AddHttpClient<Ruxip.Server.Billing.Razorpay>();
builder.Services.AddHttpClient("openai", c => c.Timeout = TimeSpan.FromSeconds(60));

// Behind Render's (or any) proxy: take the client's address and https from the proxy's headers,
// so per-IP limits are per person and the admin page's https check works.
builder.Services.Configure<Microsoft.AspNetCore.Builder.ForwardedHeadersOptions>(f =>
{
    f.ForwardedHeaders = Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor
                       | Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedProto;
    f.ForwardLimit = 1;        // only the entry the proxy itself added
    f.KnownNetworks.Clear();   // the proxy's address isn't fixed on these hosts
    f.KnownProxies.Clear();
});

var app = builder.Build();
if (options.BehindProxy) app.UseForwardedHeaders();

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
app.MapAuth();
app.MapPlan();
app.MapVoice();

if (TokenService.CreatedNewKey)
    app.Logger.LogWarning(
        "Created a new signing key in {Dir}. If this happens on every restart, the data folder is not on a " +
        "persistent disk: sign-ins (and, with json or sqlite, users and orders) are being lost. Mount a disk there, " +
        "or set Server__SigningKey and use Server__Database=postgres.", options.DataDirectory);

// Same rule as the relay itself (LlmChain), so this line always explains what /v1/plan will do.
var chain = LlmChain.Order(options);
if (chain.Count == 0)
    app.Logger.LogWarning("No AI provider has an API key, so /v1/plan will answer 503. Sign-in still works.");
else
    app.Logger.LogInformation("AI providers in order: {Chain}.", string.Join(" → ", chain));

app.Logger.LogInformation(
    "{Service} ready. Password sign-in {Password}. Email {Email}. Free credits a day: {Limit:N0}.",
    options.ServiceName,
    options.EnablePasswordLogin ? "enabled" : "disabled",
    emailOptions.IsConfigured ? (emailOptions.UsesResendApi ? "via Resend API" : "via SMTP") : "NOT configured (codes go to this log)",
    options.DailyCredits);

app.Run();
return 0;

/// <summary>Named so WebApplicationFactory and ILogger&lt;Program&gt; have something to bind to.</summary>
public partial class Program;
