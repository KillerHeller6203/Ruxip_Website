using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Ruxip.Server.Auth;
using Ruxip.Server.Persistence;

namespace Ruxip.Server.Tests;

public class ReviewFixTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "rx-review-" + Guid.NewGuid().ToString("N"));
    public ReviewFixTests() => Directory.CreateDirectory(_dir);
    public void Dispose() { try { Directory.Delete(_dir, true); } catch (IOException) { } }

    private static HttpRequest Request(string secret, Action<IHeaderDictionary> headers, string remote = "10.0.0.5")
    {
        var services = new ServiceCollection().AddSingleton(new ServerOptions { WebsiteSecret = secret }).BuildServiceProvider();
        var ctx = new DefaultHttpContext { RequestServices = services };
        ctx.Connection.RemoteIpAddress = System.Net.IPAddress.Parse(remote);
        headers(ctx.Request.Headers);
        return ctx.Request;
    }

    [Fact]
    public void Website_visitors_are_counted_one_by_one()
    {
        var a = Request("s3cret", h => { h[Http.SiteHeader] = "s3cret"; h[Http.ClientIpHeader] = "203.0.113.7"; });
        var b = Request("s3cret", h => { h[Http.SiteHeader] = "s3cret"; h[Http.ClientIpHeader] = "198.51.100.9"; });
        Assert.NotEqual(Http.ClientIp(a), Http.ClientIp(b));
    }

    [Fact]
    public void A_visitor_ip_without_the_secret_is_ignored()
    {
        var forged = Request("s3cret", h => { h[Http.SiteHeader] = "guess"; h[Http.ClientIpHeader] = "1.2.3.4"; });
        Assert.Equal("10.0.0.5", Http.ClientIp(forged));
        var noSecretConfigured = Request("", h => { h[Http.SiteHeader] = ""; h[Http.ClientIpHeader] = "1.2.3.4"; });
        Assert.Equal("10.0.0.5", Http.ClientIp(noSecretConfigured));
    }

    [Fact]
    public void Behind_a_proxy_the_last_forwarded_address_counts()
    {
        var r = Request("", h => h["X-Forwarded-For"] = "6.6.6.6, 203.0.113.7");   // first part is client-supplied
        Assert.Equal("203.0.113.7", Http.ClientIp(r));
    }

    [Fact]
    public void Voice_is_charged_by_length()
    {
        Assert.Equal(100, VoiceEndpoints.CostOf(44 + 16_000, 2000));                       // half a second: the minimum
        Assert.Equal(2000, VoiceEndpoints.CostOf(44 + VoiceEndpoints.WavBytesPerSecond * 60, 2000));
        Assert.Equal(10_000, VoiceEndpoints.CostOf(44 + VoiceEndpoints.WavBytesPerSecond * 300, 2000));
    }

#if SQLITE
    [Fact]
    public void Old_json_is_imported_once_and_never_again()
    {
        var json = Path.Combine(_dir, "users.json");
        new JsonFileDocs<UserRecord>(json).Save([new UserRecord { Id = "old", Email = "old@example.com" }]);

        var docs = new Storage(new ServerOptions { DataDirectory = _dir, Database = "sqlite" }).For<UserRecord>("users", u => u.Id);
        Assert.Single(docs.Load());
        Assert.False(File.Exists(json));
        Assert.True(File.Exists(json + ".imported"));

        docs.Save([]);   // every account deleted
        var again = new Storage(new ServerOptions { DataDirectory = _dir, Database = "sqlite" }).For<UserRecord>("users", u => u.Id);
        Assert.Empty(again.Load());   // not brought back
    }
#endif
}
