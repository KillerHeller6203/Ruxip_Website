using AiWindowsHelper.Core.Planning;

namespace Ruxip.Server.Tests;

public class LlmChainTests
{
    private static ServerOptions Opts(string main, string fallbacks, string anthropicKey = "", string openAiKey = "") =>
        new() { Provider = main, Fallbacks = fallbacks, AnthropicApiKey = anthropicKey, OpenAiApiKey = openAiKey };

    [Fact]
    public void Single_provider_when_no_fallbacks()
        => Assert.IsType<AnthropicProvider>(LlmChain.Build(Opts("anthropic", "", "a-key")));

    [Fact]
    public void Fallback_is_added_when_it_has_a_key()
        => Assert.IsType<FallbackLlmProvider>(LlmChain.Build(Opts("anthropic", "openai", "a-key", "o-key")));

    [Fact]
    public void Fallback_without_a_key_is_ignored()
        => Assert.IsType<AnthropicProvider>(LlmChain.Build(Opts("anthropic", "openai", "a-key")));

    [Fact]
    public void Missing_main_key_still_reports_unavailable_not_a_crash_on_boot()
        => Assert.Throws<LlmUnavailableException>(() => LlmChain.Build(Opts("anthropic", "")));

    [Fact]
    public void Blank_unknown_or_claude_mean_anthropic_like_before()
    {
        foreach (var name in new[] { "", "claude", "Anthropic", "mystery" })
            Assert.IsType<AnthropicProvider>(LlmChain.Build(Opts(name, "", "a-key")));
        Assert.IsType<OpenAiProvider>(LlmChain.Build(Opts("gpt", "", "", "o-key")));
    }

    [Fact]
    public void A_fallback_with_a_key_is_used_when_the_main_one_has_none()
        => Assert.IsType<OpenAiProvider>(LlmChain.Build(Opts("anthropic", "openai", "", "o-key")));
}
