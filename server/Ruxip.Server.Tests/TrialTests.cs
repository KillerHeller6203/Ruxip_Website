using System.Text.Json;

namespace Ruxip.Server.Tests;

/// <summary>Trying Ruxip before signing up: a few requests per PC, counted per request, not per call.</summary>
public class TrialTests
{
    private static JsonElement Body(string json) => JsonDocument.Parse(json).RootElement;

    [Fact]
    public void Only_what_the_person_typed_counts_as_a_request()
    {
        Assert.True(PlanRelay.IsNewRequest(Body("""{"messages":[{"role":"system","text":"x"},{"role":"user","text":"make it brighter"}]}""")));
        Assert.False(PlanRelay.IsNewRequest(Body("""{"messages":[{"role":"user","text":"x"},{"role":"assistant","toolCall":{"name":"propose_plan"}},{"role":"tool","toolCallId":"c","text":"[OK]"}]}""")));
        Assert.False(PlanRelay.IsNewRequest(Body("""{"messages":[]}""")));
        Assert.False(PlanRelay.IsNewRequest(Body("""{"messages":["not an object"]}""")));
    }

    [Fact]
    public void A_pc_always_gets_the_same_trial_and_its_key_is_never_stored()
    {
        var a = AuthEndpoints.TrialEmail("device-key-1234567890");
        Assert.Equal(a, AuthEndpoints.TrialEmail("device-key-1234567890"));
        Assert.NotEqual(a, AuthEndpoints.TrialEmail("device-key-1234567891"));
        Assert.DoesNotContain("device-key", a);
        Assert.EndsWith("@trial.invalid", a);   // .invalid can never receive mail, so no one can sign in as it
        Assert.Null(Http.NormalizeEmail("bob") );
    }
}
