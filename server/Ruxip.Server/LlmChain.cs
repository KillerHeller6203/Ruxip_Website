using AiWindowsHelper.Core.Planning;

namespace Ruxip.Server;

/// <summary>
/// The AI behind the relay: the main provider, then any fallbacks, in order. Only providers that
/// have a key are used, so a fallback with a key still works when the main one has none. If the
/// one in use is down, out of credit or rate-limiting, the next answers the same conversation.
/// </summary>
public static class LlmChain
{
    /// <summary>
    /// "openai" (or "gpt") means OpenAI; anything else means Anthropic, as it always did, including
    /// a blank value and "claude". An unknown name must never take the assistant down.
    /// </summary>
    public static string Normalise(string? name) =>
        (name ?? "").Trim().ToLowerInvariant() is "openai" or "gpt" ? "openai" : "anthropic";

    /// <summary>The providers in the order they will be tried, keeping only those with a key.</summary>
    public static List<string> Order(ServerOptions o)
    {
        var names = new List<string> { Normalise(o.Provider) };
        names.AddRange(o.Fallbacks.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(Normalise));
        return names.Distinct().Where(n => HasKey(o, n)).ToList();
    }

    public static bool HasKey(ServerOptions o, string normalisedName) =>
        normalisedName == "openai" ? !string.IsNullOrWhiteSpace(o.OpenAiApiKey) : !string.IsNullOrWhiteSpace(o.AnthropicApiKey);

    public static ILlmProvider Build(ServerOptions o)
    {
        var providers = Order(o)
            .Select(n => n == "openai"
                ? (ILlmProvider)new OpenAiProvider(o.OpenAiApiKey, o.OpenAiModel)
                : new AnthropicProvider(o.AnthropicApiKey, o.AnthropicModel))
            .ToList();

        if (providers.Count == 0)
            throw new LlmUnavailableException("server", "no AI provider has an API key");
        return providers.Count == 1 ? providers[0] : new FallbackLlmProvider(providers);
    }

    /// <summary>
    /// The cheaper model for simple commands, with the usual chain behind it if it fails. Null when
    /// it's turned off, or the main provider isn't Anthropic or has no key.
    /// </summary>
    public static ILlmProvider? BuildSimple(ServerOptions o)
    {
        if (string.IsNullOrWhiteSpace(o.SimpleModel) || Normalise(o.Provider) != "anthropic" || !HasKey(o, "anthropic"))
            return null;
        return new FallbackLlmProvider([new AnthropicProvider(o.AnthropicApiKey, o.SimpleModel.Trim()), Build(o)]);
    }
}

/// <summary>The cheaper model for simple commands (LlmChain.BuildSimple), built on first use; its value may be null.</summary>
public sealed record SimpleLlm(Lazy<ILlmProvider?> Provider);
