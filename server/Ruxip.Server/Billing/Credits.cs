using AiWindowsHelper.Core.Planning;

namespace Ruxip.Server.Billing;

/// <summary>
/// The price of one model, in US dollars per million tokens, as the provider charges it.
/// Keep these in step with the providers' price pages: credits are only as right as these.
/// </summary>
public sealed class ModelPrice
{
    public double Input { get; set; }
    public double Output { get; set; }
    public double CacheRead { get; set; }
    public double CacheWrite { get; set; }
}

/// <summary>
/// Credits: what everything costs a user, measured in what it costs us.
///
/// One credit is a fixed amount of real AI cost (Server:CreditMicroUsd, $0.005 by default), so a
/// request is charged for what it actually used: new prompt tokens, cached prompt tokens (much
/// cheaper), reply tokens (several times dearer) and pictures, each at its model's price. People
/// see credits ("a simple request is about 1–2 credits"), never tokens.
///
/// Amounts are kept in milli-credits (1 credit = 1,000) so small requests round fairly.
/// </summary>
public static class Credits
{
    public const int Milli = 1000;

    /// <summary>Reply tokens assumed for a request before it runs (most replies are far shorter).</summary>
    public const int ExpectedOutputTokens = 800;

    /// <summary>The price for a model: the longest name in Server:Pricing that starts it, else the dearest listed.</summary>
    public static ModelPrice PriceFor(string? model, ServerOptions o)
    {
        var name = model ?? "";
        var match = o.Pricing
            .Where(p => name.StartsWith(p.Key, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(p => p.Key.Length)
            .Select(p => p.Value)
            .FirstOrDefault();
        // An unknown model is charged at the dearest price we know: never undercharge by accident.
        return match ?? o.Pricing.Values.OrderByDescending(p => p.Input + p.Output).FirstOrDefault()
            ?? new ModelPrice { Input = 3, Output = 15, CacheRead = 0.3, CacheWrite = 3.75 };
    }

    /// <summary>What a request really cost, in millionths of a dollar, from the usage the provider reported.</summary>
    public static double CostMicroUsd(TokenUsage usage, ServerOptions o)
    {
        var p = PriceFor(usage.Model, o);
        var fresh = Math.Max(0, usage.InputTokens - usage.CacheReadTokens - usage.CacheWriteTokens);
        return fresh * p.Input + usage.CacheReadTokens * p.CacheRead + usage.CacheWriteTokens * p.CacheWrite + usage.OutputTokens * p.Output;
    }

    /// <summary>Dollars-in-millionths to milli-credits, rounded up (at least 1 for anything that cost something).</summary>
    public static int ToMilli(double microUsd, ServerOptions o) =>
        microUsd <= 0 ? 0 : (int)Math.Min(int.MaxValue, Math.Max(1, Math.Ceiling(microUsd * Milli / Math.Max(1, o.CreditMicroUsd))));

    /// <summary>What a finished request costs in milli-credits.</summary>
    public static int Charge(TokenUsage usage, ServerOptions o) => ToMilli(CostMicroUsd(usage, o), o);

    /// <summary>
    /// What to hold before a request runs: its prompt as counted by PlanRelay.EstimateTokens, with
    /// Ruxip's fixed instructions priced as cached (they nearly always are), plus a usual reply.
    /// </summary>
    public static int Estimate(int promptTokens, string? model, ServerOptions o)
    {
        var p = PriceFor(model, o);
        var instructions = Math.Min(promptTokens, InstructionTokens);
        var fresh = promptTokens - instructions;
        return ToMilli(fresh * p.Input + instructions * p.CacheRead + ExpectedOutputTokens * p.Output, o);
    }

    /// <summary>About how many tokens Ruxip's fixed instructions are (4 characters a token).</summary>
    public static readonly int InstructionTokens = ToolDefinitions.SystemPrompt.Length / 4;

    public static int DailyMilli(Auth.UserRecord user, ServerOptions o) =>
        (user.IsPro(DateTimeOffset.UtcNow) ? o.ProDailyCredits : o.DailyCredits) * Milli;

    /// <summary>"12", "0.5", "1,250": credits as people read them (one decimal under 10).</summary>
    public static string Show(long milli)
    {
        var credits = milli / (double)Milli;
        return credits < 10 && milli % Milli != 0 ? credits.ToString("0.#") : Math.Floor(credits).ToString("N0");
    }
}
