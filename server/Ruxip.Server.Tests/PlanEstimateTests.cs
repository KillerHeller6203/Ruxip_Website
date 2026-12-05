using System.Text.Json;
using Ruxip.Server;
using Xunit;

namespace Ruxip.Server.Tests;

public class PlanEstimateTests
{
    [Fact]
    public void Text_counts_about_four_characters_a_token()
    {
        var body = JsonDocument.Parse($$"""{"messages":[{"role":"user","content":"{{new string('a', 4000)}}"}]}""").RootElement;
        var n = PlanRelay.EstimateTokens(body);
        Assert.InRange(n, 1000, 1010);
    }

    [Fact]
    public void A_picture_counts_as_a_fixed_amount_not_its_size()
    {
        var picture = new string('Q', 3_000_000);
        var body = JsonDocument.Parse($$"""{"messages":[{"content":[{"type":"image","data":"{{picture}}"}]}]}""").RootElement;
        Assert.InRange(PlanRelay.EstimateTokens(body), 1000, 3000);
    }

    [Fact]
    public void The_apps_pictures_count_as_a_fixed_amount()
    {
        var picture = new string('Q', 3_000_000);
        var body = JsonDocument.Parse($$"""{"messages":[{"role":"user","content":"look","images":[{"mediaType":"image/png","data":"{{picture}}"}]}]}""").RootElement;
        Assert.InRange(PlanRelay.EstimateTokens(body), 1000, 3000);
    }

    [Fact]
    public void Long_text_without_spaces_is_text_not_a_picture()
    {
        var json = new string('x', 400_000);   // minified JSON, a long log line…
        var body = JsonDocument.Parse($$"""{"messages":[{"role":"user","content":"{{json}}"}]}""").RootElement;
        Assert.True(PlanRelay.EstimateTokens(body) >= 100_000);
    }

    [Fact]
    public void Chinese_and_other_scripts_count_one_character_a_token()
    {
        var text = new string('字', 30_000);
        var body = JsonDocument.Parse($$"""{"messages":[{"role":"user","content":"{{text}}"}]}""").RootElement;
        Assert.True(PlanRelay.EstimateTokens(body) >= 30_000);
    }
}
