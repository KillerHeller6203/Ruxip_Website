using System.Text.Json;
using AiWindowsHelper.Core.Planning;
using Ruxip.Server.Auth;
using static Ruxip.Server.Http;

namespace Ruxip.Server;

/// <summary>The relay: signed-in apps send a chat, we answer it with the key kept here.</summary>
public static class PlanEndpoints
{
    public static void MapPlan(this WebApplication app)
    {

        app.MapPost("/v1/plan", async (
            HttpRequest req, TokenService tokens, UserStore users, ServerOptions o,
            PlanRelay relay, RateLimiter limiter, ILogger<Program> log, CancellationToken ct) =>
        {
            var userId = tokens.Validate(BearerToken(req));
            if (userId is null) return Error(401, "Sign in again.");

            var user = users.FindById(userId);
            if (user is null || user.Blocked) return Error(403, "This account is not active.");

            if (!limiter.Allow($"plan:{userId}", 60, TimeSpan.FromMinutes(1)))
                return Error(429, "You're going too fast. Wait a moment.");

            var limit = DailyLimitFor(user, o);
            if (!users.TryConsumeQuota(userId, 0, limit, out var usedToday))
                return Error(402, $"You've used your allowance for today ({limit:N0} tokens). It resets at midnight UTC." +
                                  (user.IsPro(DateTimeOffset.UtcNow) ? "" : " Pro has ten times more."));

            // A screenshot is about 5 MB of base64 at most; anything far bigger is not a real chat.
            if (req.ContentLength is > PlanRelay.MaxBodyBytes) return Error(413, "That request is too big.");

            JsonElement body;
            try { body = await JsonSerializer.DeserializeAsync<JsonElement>(req.Body, cancellationToken: ct); }
            catch (JsonException) { return Error(400, "The request was not valid JSON."); }

            // The provider bills before we learn the real count, so a request that clearly can't fit in
            // what is left today is refused up front instead of going over the allowance.
            if (limit > 0 && usedToday + PlanRelay.EstimateTokens(body) > limit)
                return Error(402, $"This conversation is too long for what's left of today's allowance ({Math.Max(0, limit - usedToday):N0} tokens). Start a new chat, or try again after midnight UTC.");

            try
            {
                var result = await relay.CompleteAsync(body, ct);
                usedToday = users.RecordUsage(userId, result.EstimatedTokens);   // counted even past the limit

                var remaining = limit > 0 ? limit - usedToday : int.MaxValue;
                var quota = limit > 0 && remaining < limit / 5
                    ? $"About {Math.Max(0, remaining):N0} of today's {limit:N0} tokens left"
                    : null;

                return Results.Json(PlanRelay.ToJson(result, quota));
            }
            catch (ArgumentException ex)
            {
                return Error(400, ex.Message);
            }
            catch (LlmUnavailableException ex)
            {
                // Our provider problem, not the user's. Never echo the reason: it can contain
                // billing state and key fragments.
                log.LogError(ex, "Upstream provider unavailable");
                return Error(503, "The assistant is unavailable right now. Try again shortly.");
            }
            catch (HttpRequestException ex)
            {
                log.LogWarning(ex, "Upstream provider error");
                return Error(503, "The assistant is busy. Try again in a moment.");
            }
        });
    }
}
