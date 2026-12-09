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
    public void The_cheaper_model_backs_onto_the_main_one_and_can_be_turned_off()
    {
        Assert.IsType<FallbackLlmProvider>(LlmChain.BuildSimple(Opts("anthropic", "", "a-key")));
        var off = Opts("anthropic", "", "a-key");
        off.SimpleModel = "";
        Assert.Null(LlmChain.BuildSimple(off));
        Assert.Null(LlmChain.BuildSimple(Opts("anthropic", "")));
        Assert.Null(LlmChain.BuildSimple(Opts("openai", "", "a-key", "o-key")));
    }

    [Theory]
    [InlineData("set volume to 30", true)]
    [InlineData("open spotify", true)]
    [InlineData("turn on bluetooth and dark mode", true)]
    [InlineData("why is my wifi so slow", false)]
    [InlineData("it didnt worked", false)]
    [InlineData("delete my old downloads", false)]
    [InlineData("night light at 10 pm every day", false)]
    [InlineData("can you check this?", false)]
    public void Only_short_clear_commands_go_to_the_cheaper_model(string typed, bool simple)
    {
        var body = System.Text.Json.JsonSerializer.SerializeToElement(new
        {
            messages = new object[]
            {
                new { role = "system", text = "instructions" },
                new { role = "user", text = typed },
                new { role = "tool", text = "[OK] something" },
            },
        });
        Assert.Equal(simple, PlanRelay.IsSimpleRequest(body));
    }

    [Fact]
    public void A_picture_always_goes_to_the_main_model()
    {
        var body = System.Text.Json.JsonSerializer.SerializeToElement(new
        {
            messages = new object[] { new { role = "user", text = "open this", images = new[] { new { mediaType = "image/png", data = "AAAA" } } } },
        });
        Assert.False(PlanRelay.IsSimpleRequest(body));
    }

    [Fact]
    public void A_fallback_with_a_key_is_used_when_the_main_one_has_none()
        => Assert.IsType<OpenAiProvider>(LlmChain.Build(Opts("anthropic", "openai", "", "o-key")));
}
