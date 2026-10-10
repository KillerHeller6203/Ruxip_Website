using System.Text.Json;
using AiWindowsHelper.Server;
using Xunit;

namespace AiWindowsHelper.Server.Tests;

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
}
