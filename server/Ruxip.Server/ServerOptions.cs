namespace Ruxip.Server;

public sealed class ServerOptions
{
    /// <summary>
    /// The server sits behind a hosting proxy (Render, Fly, Docker with a reverse proxy, a load
    /// balancer), so the client's real address and https come in X-Forwarded-For/-Proto from it.
    /// Only the proxy's own (last) entry is trusted. Turn off if the server faces the internet
    /// directly, or clients could claim any address.
    /// </summary>
    public bool BehindProxy { get; set; } = true;

    /// <summary>Where users, orders and tickets are kept: "json" (files, the default) or "sqlite" (one database file).</summary>
    public string Database { get; set; } = "json";

    /// <summary>
    /// With Database = "postgres": the database's URL (postgres://user:password@host/db) or a
    /// connection string. Set it as an environment variable (Server__PostgresUrl), never here.
    /// </summary>
    public string PostgresUrl { get; set; } = "";

    /// <summary>
    /// The key that signs sign-in tokens, base64 (at least 32 bytes). Empty: kept in
    /// DataDirectory/signing.key. Set it (Server__SigningKey) where the disk doesn't last, or
    /// every restart signs everyone out. Make one with: openssl rand -base64 64
    /// </summary>
    public string SigningKey { get; set; } = "";

    public string ServiceName { get; set; } = "Ruxip";

    /// <summary>Where the user data file, signing key and other state live.</summary>
    public string DataDirectory { get; set; } = "data";

    /// <summary>
    /// Password sign-in. Off by default: browser and email-code cover everyone without
    /// this server ever holding a password, which is one fewer thing to leak.
    /// </summary>
    public bool EnablePasswordLogin { get; set; }

    /// <summary>
    /// What one credit is worth in real AI cost, in millionths of a US dollar (5,000 = $0.005).
    /// Everything is charged in credits (Billing/Credits.cs), so this ties prices to costs.
    /// </summary>
    public int CreditMicroUsd { get; set; } = 5_000;

    /// <summary>
    /// Free credits each account gets per UTC day, used before any bought credits. 0 = none (bought
    /// credits only). This is what every free user can cost you a day: 5 × $0.005 = $0.025 at most.
    /// </summary>
    public int DailyCredits { get; set; } = 5;

    /// <summary>
    /// Requests a new PC may make before signing up (POST /v1/auth/trial). 0 switches trying
    /// without an account off.
    /// </summary>
    public int TrialRequests { get; set; } = 5;

    /// <summary>New trial accounts per address per day, and in all per day: what stops trials being farmed for free AI.</summary>
    public int TrialsPerIpPerDay { get; set; } = 3;
    public int TrialsPerDay { get; set; } = 500;

    /// <summary>Pro's daily credits (instead of the free ones), used before any bought credits.</summary>
    public int ProDailyCredits { get; set; } = 20;

    /// <summary>
    /// What each model costs, in US dollars per million tokens, matched by the start of the model's
    /// name (the longest match wins). A model not listed is charged at the dearest price here.
    /// CHECK THESE against the providers' price pages: they set what a credit buys.
    /// </summary>
    public Dictionary<string, Billing.ModelPrice> Pricing { get; set; } = new(StringComparer.OrdinalIgnoreCase)
    {
        ["claude-sonnet"] = new() { Input = 3, Output = 15, CacheRead = 0.3, CacheWrite = 3.75 },
        ["claude-haiku"] = new() { Input = 1, Output = 5, CacheRead = 0.1, CacheWrite = 1.25 },
        ["gpt-4o-mini"] = new() { Input = 0.15, Output = 0.6, CacheRead = 0.075, CacheWrite = 0.15 },
    };

    public int TokenLifetimeDays { get; set; } = 30;

    /// <summary>
    /// The website (for example https://ruxip.app). When set, the app's "Sign in" opens the
    /// website's sign-in page instead of this server's plain one, so both look the same.
    /// </summary>
    public string WebsiteUrl { get; set; } = "";

    /// <summary>
    /// A shared secret the website sends with its server-to-server calls (X-Ruxip-Site), so
    /// only the website can hand sign-in codes to the desktop app on a user's behalf.
    /// </summary>
    public string WebsiteSecret { get; set; } = "";

    /// <summary>Which provider the relay uses. "anthropic" or "openai".</summary>
    public string Provider { get; set; } = "anthropic";

    /// <summary>
    /// Providers to fall back on, in order, when the main one is down or out of credit — for example
    /// "openai". Only providers that have a key are used. Empty means no fallback.
    /// </summary>
    public string Fallbacks { get; set; } = "";

    public string AnthropicApiKey { get; set; } = "";
    public string AnthropicModel { get; set; } = "claude-sonnet-5-5";

    /// <summary>
    /// A cheaper Claude model for short, clear commands ("set volume to 30", "open spotify"): about a
    /// third of the price. Questions, problems, pictures and long requests still use AnthropicModel,
    /// and if this one fails the main one answers. Blank turns it off (Server__SimpleModel=).
    /// </summary>
    public string SimpleModel { get; set; } = "claude-haiku-5-5";
    public string OpenAiApiKey { get; set; } = "";
    public string OpenAiModel { get; set; } = "gpt-4o-mini";

    /// <summary>OpenAI's speech-to-text model for the app's microphone (needs OpenAiApiKey).</summary>
    public string TranscribeModel { get; set; } = "gpt-4o-mini-transcribe";

    /// <summary>What one minute of speech-to-text costs, in millionths of a US dollar (see VoiceEndpoints.CostOf).</summary>
    public int VoiceMicroUsdPerMinute { get; set; } = 3_000;
}
