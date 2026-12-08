using Microsoft.Extensions.Configuration;
using AiWindowsHelper.Core.Planning;
using Ruxip.Server.Billing;

namespace Ruxip.Server.Tests;

/// <summary>One credit is a fixed slice of real AI cost; requests are charged for what they used.</summary>
public class CreditsTests
{
    private static readonly ServerOptions O = new();   // $0.005 a credit, Sonnet at $3 / $15 / $0.30 cached

    [Fact]
    public void Reply_tokens_cost_more_than_prompt_tokens()
    {
        var reading = Credits.Charge(new TokenUsage(1_000, 0, "claude-sonnet-5-5"), O);
        var writing = Credits.Charge(new TokenUsage(0, 1_000, "claude-sonnet-5-5"), O);
        Assert.Equal(5 * reading, writing);
    }

    [Fact]
    public void Cached_instructions_are_charged_at_the_cache_price()
    {
        // A simple request: 11,000 cached instruction tokens, 300 new, a 300-token reply.
        var cached = Credits.Charge(new TokenUsage(11_300, 300, "claude-sonnet-5-5", CacheReadTokens: 11_000), O);
        var uncached = Credits.Charge(new TokenUsage(11_300, 300, "claude-sonnet-5-5"), O);
        Assert.InRange(cached, 1_000, 2_000);     // about 1.7 credits
        Assert.True(uncached > 4 * cached);
    }

    [Fact]
    public void Unknown_models_pay_the_dearest_price_and_cheap_ones_their_own()
    {
        var usage = (string model) => Credits.Charge(new TokenUsage(10_000, 1_000, model), O);
        Assert.Equal(usage("claude-sonnet-5-5"), usage("some-new-model"));
        Assert.True(usage("gpt-4o-mini") < usage("claude-sonnet-5-5") / 10);
    }

    [Fact]
    public void The_estimate_prices_the_instructions_as_cached_and_leaves_room_for_a_reply()
    {
        var estimate = Credits.Estimate(Credits.InstructionTokens + 500, "claude-sonnet-5-5", O);
        var typical = Credits.Charge(new TokenUsage(Credits.InstructionTokens + 500, 300, "claude-sonnet-5-5", CacheReadTokens: Credits.InstructionTokens), O);
        Assert.True(estimate >= typical);
        Assert.True(estimate < 4 * typical);
    }

    [Fact]
    public void Writing_the_shared_cache_costs_the_same_as_reading_it()
    {
        // The first request after the cache cools down writes the shared tools and instructions.
        var shared = Credits.SharedPrefixTokens;
        var first = Credits.Charge(new TokenUsage(shared + 500, 300, "claude-sonnet-5-5", CacheWriteTokens: shared), O);
        var later = Credits.Charge(new TokenUsage(shared + 500, 300, "claude-sonnet-5-5", CacheReadTokens: shared), O);
        Assert.Equal(later, first);
        Assert.True(first < 4_000, $"A simple first request cost {first / 1000.0:0.#} credits.");
    }

    [Theory]
    [InlineData("tool", "[FAILED] Swap the mouse buttons — Windows didn't take the change", true)]
    [InlineData("tool", "[OK] Open Mouse\n[FAILED] Swap the mouse buttons — no", false)]
    [InlineData("tool", "[OK] Set volume to 30", false)]
    [InlineData("user", "[FAILED] typed by the person", false)]
    public void Only_a_reply_to_all_failed_steps_is_free(string role, string text, bool free)
    {
        var body = System.Text.Json.JsonSerializer.SerializeToElement(new
        {
            messages = new[] { new { role = "user", text = "hi" }, new { role, text } },
        });
        Assert.Equal(free, PlanRelay.OnlyFailuresCameBack(body));
    }

    [Theory]
    [InlineData(0, "0")]
    [InlineData(500, "0.5")]
    [InlineData(1_700, "1.7")]
    [InlineData(12_400, "12")]
    [InlineData(1_250_000, "1,250")]
    public void Credits_read_simply(long milli, string shown) =>
        Assert.Equal(shown, Credits.Show(milli));

    [Fact]
    public void Something_that_cost_anything_costs_at_least_a_thousandth()
    {
        Assert.Equal(1, Credits.ToMilli(0.0001, O));
        Assert.Equal(0, Credits.ToMilli(0, O));
    }

    [Fact]
    public void A_credit_pack_is_added_once_even_if_checkout_and_the_webhook_both_arrive()
    {
        var dir = Path.Combine(Path.GetTempPath(), "rx-pack-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var users = new Auth.UserStore(Path.Combine(dir, "users.json"));
            var orders = new OrderStore(Path.Combine(dir, "orders.json"));
            var id = users.GetOrCreate("a@example.com").Id;
            var order = new OrderRecord { OrderId = "order_1", UserId = id, Period = Razorpay.CreditsKind, Credits = 300, AmountPaise = 24_900 };
            orders.Add(order);

            Assert.NotNull(AccountEndpoints.Pay(order, "pay_1", users, orders));
            Assert.Null(AccountEndpoints.Pay(order, "pay_1", users, orders));
            var user = users.FindById(id)!;
            Assert.Equal(300 * Credits.Milli, user.CreditBalance);
            Assert.False(user.IsPro(DateTimeOffset.UtcNow));   // a pack is not Pro
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void Packs_from_the_settings_file_replace_the_defaults()
    {
        var config = new Microsoft.Extensions.Configuration.ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Billing:Packs:0:Id"] = "only", ["Billing:Packs:0:Credits"] = "50", ["Billing:Packs:0:Paise"] = "4900",
        }).Build();
        var fromFile = Microsoft.Extensions.Configuration.ConfigurationBinder.Get<BillingOptions>(config.GetSection("Billing"))!;
        Assert.Equal(["only"], fromFile.EffectivePacks.Select(p => p.Id));
        Assert.Equal(3, new BillingOptions().EffectivePacks.Count);
    }
}
