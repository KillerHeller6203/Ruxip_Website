using System.Text.Json;
using AiWindowsHelper.Core.Planning;
using Ruxip.Server.Auth;
using Ruxip.Server.Billing;
using static Ruxip.Server.Http;

namespace Ruxip.Server;

/// <summary>The relay: signed-in apps send a chat, we answer it with the key kept here.</summary>
public static class PlanEndpoints
{
    public static void MapPlan(this WebApplication app)
    {

        app.MapPost("/v1/plan", async (
            HttpRequest req, TokenService tokens, UserStore users, ServerOptions o,
            PlanRelay relay, RateLimiter limiter, Support.MetricsStore metrics, ILogger<Program> log, CancellationToken ct) =>
        {
            var userId = tokens.Validate(BearerToken(req));
            if (userId is null) return Error(401, "Sign in again.");

            var user = users.FindById(userId);
            if (user is null || user.Blocked) return Error(403, "This account is not active.");

            if (!limiter.Allow($"plan:{userId}", 60, TimeSpan.FromMinutes(1)))
                return Error(429, "You're going too fast. Wait a moment.");

            var now = DateTimeOffset.UtcNow;
            var limit = Credits.DailyMilli(user, o);
            if (!users.TryConsumeQuota(userId, 0, limit, out _) && user.CreditsLeft(now) <= 0)
                return Error(402, OutOfCredits(user, o, now));

            // A screenshot is about 5 MB of base64 at most; anything far bigger is not a real chat.
            if (req.ContentLength is > PlanRelay.MaxBodyBytes) return Error(413, "That request is too big.");
            LimitBody(req, PlanRelay.MaxBodyBytes);

            JsonElement body;
            try { body = await JsonSerializer.DeserializeAsync<JsonElement>(req.Body, cancellationToken: ct); }
            catch (JsonException) { return Error(400, "The request was not valid JSON."); }

            // A plain general-chat request (poem, story, homework) is not what Ruxip is for: answer it with a
            // fixed message, free, without calling the AI.
            if (PlanRelay.IsOffTopic(body))
                return Results.Json(new System.Text.Json.Nodes.JsonObject { ["text"] = PlanRelay.OffTopicReply, ["toolCall"] = null });

            // The provider bills before we learn the real cost, so an estimate is set aside first (daily
            // credits, then bought ones), in one step with the check so parallel requests can't all slip
            // through, and swapped for the real cost afterwards. A request that can't fit is refused.
            // A trial counts what the person asked, not each call: running a plan and answering
            // afterwards are more calls for the same request.
            var trialRequest = user.IsTrial && PlanRelay.IsNewRequest(body);
            if (trialRequest && user.TrialRequests >= o.TrialRequests)
                return Error(402, TrialOverMessage, TrialOverCode);

            var model = PrimaryModel(o);
            var estimate = Credits.Estimate(PlanRelay.EstimateTokens(body), model, o);
            // A long answer to read (a disk-usage list, say) can be estimated above what is left even though
            // the person still has credits. Hold what they have instead of refusing: the real cost is settled
            // afterwards, and any overrun stays counted on the day.
            var available = (limit > 0 ? Math.Max(0, limit - user.UsedToday) : int.MaxValue / 2) + user.CreditsLeft(now);
            if (estimate > available && available >= Credits.Milli) estimate = (int)available;
            if (users.TryHold(userId, estimate, limit, now) is not { } hold)
                return Error(402, user.CreditsLeft(now) > 0 || limit - user.UsedToday > 0
                    ? "This conversation is too long for the credits you have left. Start a new chat, or add credits."
                    : OutOfCredits(user, o, now));

            var settled = false;
            try
            {
                var result = await relay.CompleteAsync(body, ct, preferSimple: PlanRelay.IsSimpleRequest(body));
                // Explaining that every step just failed is free: nobody should pay for "that didn't work".
                var cost = PlanRelay.OnlyFailuresCameBack(body)
                    ? 0
                    : Credits.Charge(result.Usage ?? new TokenUsage(result.EstimatedTokens, 0, model), o);
                var after = users.Settle(userId, hold, cost, limit, DateTimeOffset.UtcNow) ?? user;   // counted even past the limit
                settled = true;
                if (trialRequest) after = users.Update(userId, u => u.TrialRequests++) ?? after;

                var newRequest = PlanRelay.IsNewRequest(body);
                var costUsd = Credits.CostMicroUsd(result.Usage ?? new TokenUsage(result.EstimatedTokens, 0, model), o);
                metrics.Change(m =>
                {
                    m.AiCalls++;
                    m.CostMicroUsd += costUsd;
                    m.Active.Add(Support.MetricsStore.Mark(userId));
                    if (!newRequest) return;
                    m.Requests++;
                    if (user.IsTrial) m.TrialRequests++;
                    if (user.IsPro(now)) m.ProRequests++;
                    if (hold.FromCredits > 0) m.CreditRequests++;
                });
                var json = PlanRelay.ToJson(result, after.IsTrial ? TrialNote(after, o) : QuotaNote(after, limit, o));
                if (after.IsTrial) json["trial"] = new System.Text.Json.Nodes.JsonObject { ["left"] = Math.Max(0, o.TrialRequests - after.TrialRequests), ["total"] = o.TrialRequests };
                return Results.Json(json);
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
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Anything else would reach the app as a bare 500. Log what it was (type, message, stack) so the
                // Render logs show the cause, and tell the app to try again; the hold is returned below.
                log.LogError(ex, "Plan request failed unexpectedly ({Type})", ex.GetType().Name);
                return Error(500, "Something went wrong on our side. Try again in a moment.");
            }
            finally
            {
                // Failed or cancelled: give the hold back.
                if (!settled) users.Settle(userId, hold, 0, limit, DateTimeOffset.UtcNow);
            }
        });
    }

    /// <summary>The model the relay tries first, for estimates (the real charge uses the model that answered).</summary>
    public static string PrimaryModel(ServerOptions o) =>
        o.Provider.Equals("openai", StringComparison.OrdinalIgnoreCase) ? o.OpenAiModel : o.AnthropicModel;

    public static string OutOfCredits(UserRecord user, ServerOptions o, DateTimeOffset now) =>
        user.IsPro(now)
            ? "You've used today's Pro credits. They come back at midnight UTC, or add a credit pack to keep going."
            : o.DailyCredits > 0
                ? $"You've used today's {o.DailyCredits} free credits. They come back at midnight UTC, or add credits to keep going."
                : "You're out of credits. Add a credit pack to keep going.";

    /// <summary>Shown under each answer while trying Ruxip: how many tries are left.</summary>
    public static string TrialNote(UserRecord user, ServerOptions o)
    {
        var left = Math.Max(0, o.TrialRequests - user.TrialRequests);
        return left == 0
            ? "That was your last free try. Sign in to keep going: it's free, with free credits every day."
            : $"{left} of {o.TrialRequests} free tries left. Sign in any time: it's free.";
    }

    /// <summary>A short note for the app once credits run low: shown under the answer.</summary>
    public static string? QuotaNote(UserRecord user, int dailyLimit, ServerOptions o)
    {
        var now = DateTimeOffset.UtcNow;
        var dailyLeft = Math.Max(0, dailyLimit - user.UsedToday);
        var bought = user.CreditsLeft(now);
        if (dailyLeft > 0 && dailyLeft >= dailyLimit / 5) return null;               // plenty left today
        if (dailyLeft > 0) return $"{Credits.Show(dailyLeft)} of today's {dailyLimit / Credits.Milli} free credits left";
        return bought > 0 ? $"Using your credits: {Credits.Show(bought)} left" : null;
    }
}
