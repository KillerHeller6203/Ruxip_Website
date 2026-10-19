using AiWindowsHelper.Server;
using AiWindowsHelper.Server.Auth;
using AiWindowsHelper.Server.Billing;

namespace AiWindowsHelper.Server.Tests;

public class BillingTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "rx-bill-" + Guid.NewGuid().ToString("N"));

    public BillingTests() => Directory.CreateDirectory(_dir);
    public void Dispose() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

    private static Razorpay Pay(string secret = "key_secret", string hook = "hook_secret") =>
        new(new BillingOptions { KeyId = "rzp_test_x", KeySecret = secret, WebhookSecret = hook }, new HttpClient());

    [Fact]
    public void Checkout_signature_is_checked()
    {
        var sig = Razorpay.Hmac("key_secret", "order_1|pay_1");
        Assert.True(Pay().CheckoutSignatureValid("order_1", "pay_1", sig));
        Assert.True(Pay().CheckoutSignatureValid("order_1", "pay_1", sig.ToUpperInvariant()));
        Assert.False(Pay().CheckoutSignatureValid("order_1", "pay_2", sig));
        Assert.False(Pay("other").CheckoutSignatureValid("order_1", "pay_1", sig));
    }

    [Fact]
    public void Webhook_signature_needs_the_webhook_secret()
    {
        const string body = """{"event":"payment.captured"}""";
        Assert.True(Pay().WebhookSignatureValid(body, Razorpay.Hmac("hook_secret", body)));
        Assert.False(Pay().WebhookSignatureValid(body, Razorpay.Hmac("key_secret", body)));
        Assert.False(Pay(hook: "").WebhookSignatureValid(body, Razorpay.Hmac("", body)));
    }

    [Fact]
    public void Prices_come_from_the_server()
    {
        var r = new Razorpay(new BillingOptions { ProMonthlyPaise = 100, ProYearlyPaise = 900 }, new HttpClient());
        Assert.Equal(100, r.PriceFor("monthly"));
        Assert.Equal(900, r.PriceFor("yearly"));
        Assert.Equal(100, r.PriceFor("anything else"));
        Assert.Equal(TimeSpan.FromDays(365), Razorpay.PeriodLength("yearly"));
    }

    [Fact]
    public void Paying_extends_pro_once_and_stacks()
    {
        var users = new UserStore(Path.Combine(_dir, "users.json"));
        var orders = new OrderStore(Path.Combine(_dir, "orders.json"));
        var user = users.GetOrCreate("a@b.com");
        Assert.False(user.IsPro(DateTimeOffset.UtcNow));

        orders.Add(new OrderRecord { OrderId = "o1", UserId = user.Id, Period = "monthly", AmountPaise = 49900 });
        var first = AccountEndpoints.Pay(orders.Find("o1")!, "p1", users, orders);
        Assert.NotNull(first);
        Assert.True(first!.IsPro(DateTimeOffset.UtcNow));
        var until = first.PlanUntil;

        // The webhook arriving after the checkout callback changes nothing.
        Assert.Null(AccountEndpoints.Pay(orders.Find("o1")!, "p1", users, orders));
        Assert.Equal(until, users.FindById(user.Id)!.PlanUntil);

        // A second paid month adds on to the end, not from today.
        orders.Add(new OrderRecord { OrderId = "o2", UserId = user.Id, Period = "monthly", AmountPaise = 49900 });
        var second = AccountEndpoints.Pay(orders.Find("o2")!, "p2", users, orders)!;
        Assert.Equal(until!.Value.AddDays(30), second.PlanUntil);

        Assert.Equal(2, orders.ForUser(user.Id).Count);
        Assert.True(new OrderStore(Path.Combine(_dir, "orders.json")).Find("o2")!.PaidAt is not null);
    }

    [Fact]
    public void Expired_pro_is_free()
    {
        var u = new UserRecord { Plan = "pro", PlanUntil = DateTimeOffset.UtcNow.AddMinutes(-1) };
        Assert.False(u.IsPro(DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Deleting_removes_the_user_and_unlinks_orders()
    {
        var users = new UserStore(Path.Combine(_dir, "users.json"));
        var orders = new OrderStore(Path.Combine(_dir, "orders.json"));
        var user = users.GetOrCreate("gone@b.com");
        orders.Add(new OrderRecord { OrderId = "o9", UserId = user.Id, Period = "yearly" });
        AccountEndpoints.Pay(orders.Find("o9")!, "p9", users, orders);

        orders.ForgetUser(user.Id);
        Assert.True(users.Delete(user.Id));
        Assert.Null(users.FindByEmail("gone@b.com"));
        Assert.Equal("deleted", orders.Find("o9")!.UserId);
        Assert.False(users.Delete(user.Id));
    }
}
