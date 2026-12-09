using System.Text.Json;
using Ruxip.Server;

namespace Ruxip.Server.Tests;

public class OffTopicTests
{
    private static JsonElement Chat(string text) =>
        JsonSerializer.Deserialize<JsonElement>(JsonSerializer.Serialize(new { messages = new[] { new { role = "user", text } } }));

    [Theory]
    [InlineData("write me a short poem about the sea")]
    [InlineData("tell me a joke")]
    [InlineData("Write a story about a dragon")]
    [InlineData("do my homework")]
    [InlineData("compose a song with lyrics about love")]
    public void General_chat_requests_are_turned_away(string text) =>
        Assert.True(PlanRelay.IsOffTopic(Chat(text)));

    [Theory]
    [InlineData("why is my pc slow")]
    [InlineData("volume 30")]
    [InlineData("create a text file on my desktop with a poem")]
    [InlineData("write a note in notepad")]
    [InlineData("clean my downloads folder")]
    [InlineData("what is using my disk space")]
    public void PC_requests_are_never_turned_away(string text) =>
        Assert.False(PlanRelay.IsOffTopic(Chat(text)));

    [Fact]
    public void A_step_result_coming_back_is_not_checked()
    {
        var body = JsonSerializer.Deserialize<JsonElement>(
            "{\"messages\":[{\"role\":\"user\",\"text\":\"write me a poem\"},{\"role\":\"tool\",\"text\":\"[OK] done\"}]}");
        Assert.False(PlanRelay.IsOffTopic(body));
    }
}
