using AiWindowsHelper.Core.Planning;

namespace Ruxip.Server;

/// <summary>
/// The AI behind the relay: the main provider, then any fallbacks that have a key. If the main one
/// is down, out of credit or rate-limiting, the next one answers the same conversation.
/// </summary>
public static class LlmChain
{
    public static ILlmProvider Build(ServerOptions o)
    {
        var order = new List<string> { o.Provider.Trim().ToLowerInvariant() };
        order.AddRange(o.Fallbacks.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(n => n.ToLowerInvariant()));

        var providers = new List<ILlmProvider>();
        foreach (var name in order.Distinct())
        {
            // The main provider is always included, so a missing key still surfaces as the usual 503.
            var isMain = name == order[0];
            switch (name)
            {
                case "openai" when isMain || o.OpenAiApiKey.Length > 0:
                    providers.Add(new OpenAiProvider(o.OpenAiApiKey, o.OpenAiModel));
                    break;
                case "anthropic" when isMain || o.AnthropicApiKey.Length > 0:
                    providers.Add(new AnthropicProvider(o.AnthropicApiKey, o.AnthropicModel));
                    break;
            }
        }

        if (providers.Count == 0) throw new LlmUnavailableException("server", $"unknown provider \"{o.Provider}\"");
        return providers.Count == 1 ? providers[0] : new FallbackLlmProvider(providers);
    }
}
