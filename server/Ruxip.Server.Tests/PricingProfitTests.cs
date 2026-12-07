using Ruxip.Server.Billing;
using Xunit;

namespace Ruxip.Server.Tests;

/// <summary>
/// Every credit pack must sell credits for at least 1.8 times their AI cost, even if every credit is
/// used, after Razorpay's fee (2% + 18% GST) and 18% GST on the sale. Change a price, a pack or the
/// daily credits and this fails before you start losing money.
/// </summary>
public class PricingProfitTests
{
    private const double RupeesPerDollar = 95;    // update when the rupee moves a lot
    private const double MinTimesCost = 1.8;

    private static double CreditCostRupees(ServerOptions o) => o.CreditMicroUsd / 1_000_000.0 * RupeesPerDollar;
    private static double NetRupees(int paise) { var p = paise / 100.0; return p / 1.18 - p * 0.0236; }

    [Fact]
    public void Every_credit_pack_keeps_a_margin()
    {
        var o = new ServerOptions();
        foreach (var pack in new BillingOptions().EffectivePacks)
        {
            var cost = pack.Credits * CreditCostRupees(o);
            Assert.True(NetRupees(pack.Paise) >= cost * MinTimesCost,
                $"{pack.Id}: ₹{NetRupees(pack.Paise):0} after fees and GST, but ₹{cost:0} of AI.");
        }
    }

    [Fact]
    public void Pro_monthly_keeps_a_margin_even_at_full_use()
    {
        var o = new ServerOptions();
        var cost = o.ProDailyCredits * 31 * CreditCostRupees(o);
        // Pro monthly may sit a little closer than packs (most people don't use every credit), but never below cost.
        Assert.True(NetRupees(new BillingOptions().ProMonthlyPaise) >= cost * 1.3,
            $"Pro monthly: ₹{NetRupees(new BillingOptions().ProMonthlyPaise):0} after fees and GST, but ₹{cost:0} of AI at full use.");
    }

    [Fact]
    public void Pro_yearly_never_loses_money_at_full_use()
    {
        var o = new ServerOptions();
        var cost = o.ProDailyCredits * 366 * CreditCostRupees(o);
        Assert.True(NetRupees(new BillingOptions().ProYearlyPaise) >= cost,
            $"Pro yearly: ₹{NetRupees(new BillingOptions().ProYearlyPaise):0} after fees and GST, but ₹{cost:0} of AI at full use.");
    }

    [Fact]
    public void Pro_gives_more_than_free_and_free_stays_cheap()
    {
        var o = new ServerOptions();
        Assert.True(o.ProDailyCredits > o.DailyCredits);
        Assert.True(o.DailyCredits * 31 * CreditCostRupees(o) <= 100, "A free user could cost more than ₹100 a month.");
    }
}
