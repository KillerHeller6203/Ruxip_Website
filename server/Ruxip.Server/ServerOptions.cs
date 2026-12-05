namespace Ruxip.Server;

public sealed class ServerOptions
{
    /// <summary>Where users, orders and tickets are kept: "json" (files, the default) or "sqlite" (one database file).</summary>
    public string Database { get; set; } = "json";

    public string ServiceName { get; set; } = "Ruxip";

    /// <summary>Where the user data file, signing key and other state live.</summary>
    public string DataDirectory { get; set; } = "data";

    /// <summary>
    /// Password sign-in. Off by default: browser and email-code cover everyone without
    /// this server ever holding a password, which is one fewer thing to leak.
    /// </summary>
    public bool EnablePasswordLogin { get; set; }

    /// <summary>
    /// Tokens one user may spend per UTC day. 0 means unlimited, which you do not
    /// want facing the public — this is the only thing standing between one
    /// enthusiastic user and your whole month's budget.
    /// </summary>
    public int DailyTokenLimit { get; set; } = 60_000;

    /// <summary>Pro's daily allowance. 0 = unlimited.</summary>
    public int ProDailyTokenLimit { get; set; } = 600_000;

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
    public string OpenAiApiKey { get; set; } = "";
    public string OpenAiModel { get; set; } = "gpt-4o-mini";

    /// <summary>OpenAI's speech-to-text model for the app's microphone (needs OpenAiApiKey).</summary>
    public string TranscribeModel { get; set; } = "gpt-4o-mini-transcribe";

    /// <summary>How much of the daily allowance one minute of speech uses (see VoiceEndpoints.CostOf).</summary>
    public int VoiceTokensPerMinute { get; set; } = 2000;
}
