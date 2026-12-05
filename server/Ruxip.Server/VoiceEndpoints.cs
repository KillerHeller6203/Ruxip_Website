using System.Net.Http.Headers;
using Ruxip.Server.Auth;
using static Ruxip.Server.Http;

namespace Ruxip.Server;

/// <summary>
/// Speech to text for the desktop app's microphone. The app records and sends a short WAV;
/// this forwards it to OpenAI's transcription with the key kept here, and returns { text }.
/// Needs Server:OpenAiApiKey (Anthropic has no speech-to-text); without it the answer is 503
/// and the app says voice isn't available yet.
/// </summary>
public static class VoiceEndpoints
{
    public const long MaxAudioBytes = 10 * 1024 * 1024;   // about 5 minutes at 16 kHz mono

    /// <summary>Counted against the daily allowance, so voice can't be used for free without limit.</summary>
    public const int TokensPerClip = 300;

    public static void MapVoice(this WebApplication app)
    {
        app.MapPost("/v1/transcribe", async (
            HttpRequest req, TokenService tokens, UserStore users, ServerOptions o,
            RateLimiter limiter, IHttpClientFactory clients, ILogger<VoiceMarker> log, CancellationToken ct) =>
        {
            var userId = tokens.Validate(BearerToken(req));
            if (userId is null) return Error(401, "Sign in again.");
            var user = users.FindById(userId);
            if (user is null || user.Blocked) return Error(403, "This account is not active.");

            if (string.IsNullOrWhiteSpace(o.OpenAiApiKey)) return Error(503, "Voice isn't switched on yet.");
            if (!limiter.Allow($"voice:{userId}", 30, TimeSpan.FromMinutes(1))) return Error(429, "You're going too fast. Wait a moment.");
            if (req.ContentLength is > MaxAudioBytes) return Error(413, "That recording is too long.");
            if (!req.HasFormContentType) return Error(400, "Send the audio as a form.");

            var limit = DailyLimitFor(user, o);
            if (!users.TryConsumeQuota(userId, 0, limit, out var usedToday) || (limit > 0 && usedToday + TokensPerClip > limit))
                return Error(402, "You've used today's allowance. It resets at midnight UTC.");

            var form = await req.ReadFormAsync(ct);
            var file = form.Files.GetFile("file");
            if (file is null || file.Length == 0) return Error(400, "No audio was sent.");
            if (file.Length > MaxAudioBytes) return Error(413, "That recording is too long.");

            using var upstream = new MultipartFormDataContent();
            var audio = new StreamContent(file.OpenReadStream());
            audio.Headers.ContentType = new MediaTypeHeaderValue("audio/wav");
            upstream.Add(audio, "file", "speech.wav");
            upstream.Add(new StringContent(o.TranscribeModel), "model");
            upstream.Add(new StringContent("json"), "response_format");
            var language = form["language"].ToString();
            if (language.Length == 2 && language.All(char.IsAsciiLetterLower)) upstream.Add(new StringContent(language), "language");

            using var call = new HttpRequestMessage(HttpMethod.Post, "https://api.openai.com/v1/audio/transcriptions") { Content = upstream };
            call.Headers.Authorization = new AuthenticationHeaderValue("Bearer", o.OpenAiApiKey);

            try
            {
                using var response = await clients.CreateClient("openai").SendAsync(call, ct);
                var body = await response.Content.ReadAsStringAsync(ct);
                if (!response.IsSuccessStatusCode)
                {
                    // Never pass OpenAI's error text on: it can mention billing and the key.
                    log.LogWarning("Transcription failed: {Status}", (int)response.StatusCode);
                    return Error(502, "The speech service didn't answer. Try again.");
                }
                users.TryConsumeQuota(userId, TokensPerClip, limit, out _);
                return Results.Content(body, "application/json");
            }
            catch (HttpRequestException ex)
            {
                log.LogWarning(ex, "Transcription unreachable");
                return Error(503, "The speech service is busy. Try again in a moment.");
            }
        }).DisableAntiforgery();
    }

    /// <summary>Only a name for the logger category.</summary>
    public sealed class VoiceMarker;
}
