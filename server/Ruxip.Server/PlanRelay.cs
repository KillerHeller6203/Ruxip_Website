using System.Text.Json;
using System.Text.Json.Nodes;
using AiWindowsHelper.Core.Planning;

namespace Ruxip.Server;

/// <summary>
/// The LLM relay. Takes the neutral conversation the app sends, calls the real
/// provider with the key that lives here, and hands back the answer.
///
/// Two deliberate choices:
///
/// The tool schema is taken from ToolDefinitions on this side and the `tools` field in
/// the request is ignored. A client cannot widen what the model may propose, which
/// matters because the whole safety model rests on that menu being fixed.
///
/// It reuses Core's providers rather than reimplementing the OpenAI and Anthropic
/// request shapes, so the server and the desktop app can never drift apart.
/// </summary>
/// <remarks>
/// The provider is resolved lazily. Building it eagerly meant a missing API key threw
/// while ASP.NET was still injecting handler parameters — so every request, including
/// unauthenticated ones, died with a 500 before the auth check ran. A configuration
/// problem on our side must not look like a client error, and must never pre-empt auth.
/// </remarks>
public sealed class PlanRelay(Lazy<ILlmProvider> provider, SimpleLlm? simple = null)
{
    /// <summary>Biggest /v1/plan body accepted (a chat plus one screenshot fits well inside).</summary>
    public const long MaxBodyBytes = 8 * 1024 * 1024;

    /// <summary>Tokens a picture costs at most, roughly, whatever its file size.</summary>
    private const int PictureTokens = 1600;

    /// <summary>
    /// A rough, generous count of the input tokens in a request (about 4 characters a token;
    /// pictures counted as a fixed amount), used to refuse requests that can't fit today.
    /// </summary>
    public static int EstimateTokens(JsonElement body)
    {
        long tokens = 0;
        var pictures = 0;
        Walk(body, inImages: false);
        return (int)Math.Min(int.MaxValue, tokens + (long)pictures * PictureTokens);

        void Walk(JsonElement e, bool inImages)
        {
            switch (e.ValueKind)
            {
                case JsonValueKind.Object:
                    // A picture is an object in an "images" array (what the app sends) or one marked as
                    // an image. Only ITS "data" gets the flat picture cost; every other long string is
                    // text and is counted in full, so minified JSON or long Chinese text can't pass as a
                    // cheap "picture" and slip past the daily allowance.
                    var isImage = inImages
                        || (e.TryGetProperty("type", out var t) && t.ValueKind == JsonValueKind.String && t.GetString() == "image")
                        || e.TryGetProperty("mediaType", out _);
                    foreach (var p in e.EnumerateObject())
                    {
                        if (isImage && p.Name == "data" && p.Value.ValueKind == JsonValueKind.String) pictures++;
                        else Walk(p.Value, inImages: p.Name == "images");
                    }
                    break;
                case JsonValueKind.Array:
                    foreach (var item in e.EnumerateArray()) Walk(item, inImages);
                    break;
                case JsonValueKind.String:
                    tokens += TextTokens(e.GetString() ?? "");
                    break;
            }
        }
    }

    /// <summary>
    /// About four characters a token for Latin text; one a token for everything else (Chinese,
    /// Japanese, Indian scripts), which is how tokenizers treat them. Leans high, never low.
    /// </summary>
    private static long TextTokens(string text)
    {
        long ascii = 0, other = 0;
        foreach (var c in text)
            if (c < 128) ascii++; else other++;
        return ascii / 4 + other;
    }

    /// <summary>EstimatedTokens is the provider's real count when it gave one, otherwise a rough guess.</summary>
    public sealed record Result(string? Text, ToolCall? Call, int EstimatedTokens, TokenUsage? Usage = null);

    public async Task<Result> CompleteAsync(JsonElement request, CancellationToken ct, bool preferSimple = false)
    {
        var conversation = ParseMessages(request);
        if (conversation.Count == 0)
            throw new ArgumentException("The request contained no messages.");

        var llm = preferSimple && simple?.Provider.Value is { } cheap ? cheap : provider.Value;
        var response = await llm.CompleteAsync(conversation, ct);

        return new Result(
            response.AssistantMessage.Text,
            response.AssistantMessage.Call,
            response.Usage?.Total ?? Estimate(conversation, response),
            response.Usage);
    }

    public static List<ChatMessage> ParseMessages(JsonElement request)
    {
        var messages = new List<ChatMessage>();

        if (!request.TryGetProperty("messages", out var array) || array.ValueKind != JsonValueKind.Array)
            return messages;

        foreach (var m in array.EnumerateArray())
        {
            var role = Str(m, "role") ?? "user";
            var text = Str(m, "text");

            switch (role.ToLowerInvariant())
            {
                case "system":
                    // Never the client's own instructions: see SafeSystem.
                    messages.Add(ChatMessage.System(SafeSystem(text)
                        ?? throw new ArgumentException("Ruxip's service only answers Ruxip's own requests.")));
                    break;

                case "assistant":
                    ToolCall? call = null;
                    if (m.TryGetProperty("toolCall", out var tc) && tc.ValueKind == JsonValueKind.Object)
                    {
                        call = new ToolCall(
                            Str(tc, "id") ?? "call_0",
                            Str(tc, "name") ?? "",
                            tc.TryGetProperty("arguments", out var args)
                                ? args.ValueKind == JsonValueKind.String ? args.GetString() ?? "{}" : args.GetRawText()
                                : "{}");
                    }
                    messages.Add(ChatMessage.Assistant(text, call));
                    break;

                case "tool":
                    messages.Add(ChatMessage.ToolResult(Str(m, "toolCallId") ?? "call_0", text ?? ""));
                    break;

                default:
                    messages.Add(ChatMessage.User(text ?? "", ParseImages(m)));
                    break;
            }
        }

        return messages;
    }

    private static List<ImageAttachment>? ParseImages(JsonElement message)
    {
        if (!message.TryGetProperty("images", out var array) || array.ValueKind != JsonValueKind.Array)
            return null;

        var images = new List<ImageAttachment>();
        foreach (var image in array.EnumerateArray())
        {
            var mediaType = Str(image, "mediaType");
            var data = Str(image, "data");

            if (mediaType is not null && data is not null && ImageAttachment.IsSupported(mediaType))
                images.Add(new ImageAttachment(mediaType, data));
        }

        return images.Count > 0 ? images : null;
    }

    /// <summary>Where the app's own per-PC part of the instructions starts (Agent.cs adds it after the prompt).</summary>
    public const string PcContextMarker = "\n\nUser's home folder: ";

    /// <summary>Most characters of per-PC context (folders, the user's memory notes) taken from the app.</summary>
    public const int MaxPcContextChars = 12_000;

    private const string TranslatorHead = "You translate the user-interface text of Ruxip, a Windows assistant app, into ";

    /// <summary>
    /// The system message that is actually sent, built from this server's own copy of Ruxip's
    /// instructions. The app's system message is only used for what can't live here: the per-PC
    /// context after <see cref="PcContextMarker"/>, or the language name for the translator.
    /// Anything else gets null and the request is refused.
    ///
    /// Without this, anyone with a free account could send their own system prompt and use the
    /// service as a general-purpose AI on our key. Taking the instructions from this side also
    /// means an older app keeps working after SystemPrompt.md changes, and gets the new wording.
    /// </summary>
    public static string? SafeSystem(string? clientText)
    {
        var text = clientText ?? "";

        var at = text.IndexOf(PcContextMarker, StringComparison.Ordinal);
        if (at >= 0)
        {
            var context = text[at..];
            if (context.Length > MaxPcContextChars) context = context[..MaxPcContextChars];
            return ToolDefinitions.SystemPrompt + context;
        }

        if (text.StartsWith(TranslatorHead, StringComparison.Ordinal))
        {
            var end = text.IndexOf(". ", TranslatorHead.Length, StringComparison.Ordinal);
            var language = end < 0 ? "" : text[TranslatorHead.Length..end];
            if (language.Length is > 0 and <= 40 && !language.Contains('\n'))
                return Translator.Instructions(language);
        }

        return null;
    }

    /// <summary>
    /// True when the last message is a step's result in which every action failed ("[FAILED]" lines and no
    /// "[OK]" ones, as the app writes them). The call that tells the person so is not charged.
    /// </summary>
    public static bool OnlyFailuresCameBack(JsonElement request) =>
        request.ValueKind == JsonValueKind.Object &&
        request.TryGetProperty("messages", out var messages) && messages.ValueKind == JsonValueKind.Array &&
        messages.GetArrayLength() > 0 && messages[messages.GetArrayLength() - 1] is { ValueKind: JsonValueKind.Object } last &&
        Str(last, "role") == "tool" && Str(last, "text") is { } text &&
        text.Contains("[FAILED]", StringComparison.Ordinal) && !text.Contains("[OK]", StringComparison.Ordinal);

    /// <summary>
    /// True when what the person last typed is a short, clear command that the cheaper model handles
    /// well: no picture, no question or problem to work out, no file hunting or scheduling. Every
    /// call for that request (planning, then answering) uses the same model.
    /// </summary>
    public static bool IsSimpleRequest(JsonElement request)
    {
        if (request.ValueKind != JsonValueKind.Object ||
            !request.TryGetProperty("messages", out var messages) || messages.ValueKind != JsonValueKind.Array)
            return false;

        JsonElement? typed = null;
        foreach (var m in messages.EnumerateArray())
        {
            if (m.ValueKind != JsonValueKind.Object) continue;
            var role = Str(m, "role") ?? "user";
            if (role == "system" && (Str(m, "text") ?? "").StartsWith(TranslatorHead, StringComparison.Ordinal)) return false;
            if (role == "user") typed = m;
        }
        if (typed is not { } last) return false;
        if (last.TryGetProperty("images", out var images) && images.ValueKind == JsonValueKind.Array && images.GetArrayLength() > 0)
            return false;

        var text = (Str(last, "text") ?? "").Trim();
        return text.Length is > 0 and <= 80 && !NotSimple.IsMatch(text);
    }

    private static readonly System.Text.RegularExpressions.Regex NotSimple = new(
        @"\?|\b(why|how|what|which|who|when|where|explain|fix|error|problem|issue|wrong|slow|crash|stuck|broken|help|" +
        @"not working|doesn'?t|didn'?t|isn'?t|won'?t|can'?t|cannot|find|search|look for|delete|remove|clean|uninstall|" +
        @"move|copy|rename|schedule|every|remind|at \d|screen|read|virus|password|script|powershell)\b",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Compiled);

    /// <summary>True when the last message is something the person typed, not a step's result coming back.</summary>
    public static bool IsNewRequest(JsonElement request) =>
        request.ValueKind == JsonValueKind.Object &&
        request.TryGetProperty("messages", out var messages) && messages.ValueKind == JsonValueKind.Array &&
        messages.GetArrayLength() > 0 && messages[messages.GetArrayLength() - 1] is { ValueKind: JsonValueKind.Object } last &&
        Str(last, "role") is null or "user";

    public static JsonObject ToJson(Result result, string? quotaMessage)
    {
        var node = new JsonObject
        {
            ["text"] = result.Text,
            ["toolCall"] = result.Call is null ? null : new JsonObject
            {
                ["id"] = result.Call.Id,
                ["name"] = result.Call.Name,
                ["arguments"] = result.Call.ArgumentsJson,
            },
        };

        if (quotaMessage is not null)
            node["quota"] = new JsonObject { ["message"] = quotaMessage };

        // So the app's Usage page shows real numbers for the hosted service too.
        if (result.Usage is { } usage)
            node["usage"] = new JsonObject
            {
                ["input"] = usage.InputTokens, ["output"] = usage.OutputTokens, ["model"] = usage.Model,
                ["cache_read"] = usage.CacheReadTokens, ["cache_write"] = usage.CacheWriteTokens,
            };

        return node;
    }

    /// <summary>
    /// A rough token count for metering, from character length.
    ///
    /// Good enough to stop one user emptying the account, and wrong enough that a
    /// real deployment should replace it with the usage figures the provider returns
    /// in its response. Images in particular cost far more than their base64 length
    /// suggests, so this undercounts them.
    /// </summary>
    private static int Estimate(IReadOnlyList<ChatMessage> conversation, PlanResponse response)
    {
        var chars = conversation.Sum(m => (m.Text?.Length ?? 0) + (m.Call?.ArgumentsJson.Length ?? 0));
        chars += response.AssistantMessage.Text?.Length ?? 0;
        chars += response.AssistantMessage.Call?.ArgumentsJson.Length ?? 0;

        // Images are billed per tile, not per character; this is a flat stand-in.
        var images = conversation.Sum(m => m.Images?.Count ?? 0);

        return chars / 4 + images * 1_500;
    }

    /// <summary>What a person gets, at no cost, when they ask Ruxip for something that has nothing to do with their PC.</summary>
    public const string OffTopicReply =
        "I'm built to help with your Windows PC, so I can't write that. I can change settings, find and tidy files, " +
        "check why the PC is slow, and fix problems. Try something like \"why is my PC slow?\" or \"clean up my Downloads\".";

    /// <summary>
    /// True when what the person just typed is plainly a general-chat request (a poem, a story, an
    /// essay, a joke, lyrics, homework) and says nothing about files or the PC. These are answered
    /// with <see cref="OffTopicReply"/> before any AI call, so nobody can use the free credits as a
    /// free chatbot and nothing is charged. The prompt tells the AI the same, but a prompt is only a
    /// request; this check is the guarantee for the clear cases.
    /// </summary>
    public static bool IsOffTopic(JsonElement request)
    {
        if (!IsNewRequest(request)) return false;
        var messages = request.GetProperty("messages");
        var last = messages[messages.GetArrayLength() - 1];
        if (last.TryGetProperty("images", out var images) && images.ValueKind == JsonValueKind.Array && images.GetArrayLength() > 0)
            return false;

        var text = (Str(last, "text") ?? "").Trim();
        if (text.Length == 0 || text.Length > 400) return false;
        return OffTopic.IsMatch(text) && !PcWords.IsMatch(text);
    }

    private static readonly System.Text.RegularExpressions.Regex OffTopic = new(
        @"\b(write|compose|make up|create|tell|give)\b.{0,40}\b(poem|poetry|story|stories|essay|song|lyrics|joke|jokes|haiku|limerick|rap|riddle|speech|sonnet)\b|" +
        @"\bhomework\b|\b(do|solve|finish) my (assignment|homework|exam|quiz)\b",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Compiled);

    private static readonly System.Text.RegularExpressions.Regex PcWords = new(
        @"\b(file|files|folder|folders|notepad|document|documents|desktop|downloads|clipboard|save|saved|text file|txt|pc|computer|windows|laptop|screen|wallpaper)\b",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Compiled);

    private static string? Str(JsonElement el, string name) =>
        el.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
}
