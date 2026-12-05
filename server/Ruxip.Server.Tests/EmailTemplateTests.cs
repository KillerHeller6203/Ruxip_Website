using Ruxip.Server.Auth;

namespace Ruxip.Server.Tests;

public class EmailTemplateTests
{
    [Fact]
    public void Subject_leads_with_the_code_so_it_shows_in_notifications()
        => Assert.Equal("123456 is your Ruxip sign-in code", EmailTemplates.CodeSubject("123456", "Ruxip"));

    [Fact]
    public void Text_and_html_both_carry_the_code_and_the_ten_minute_limit()
    {
        Assert.Contains("482913", EmailTemplates.CodeText("482913", "Ruxip"));
        var html = EmailTemplates.CodeHtml("482913", "Ruxip");
        Assert.Contains("482913", html);
        Assert.Contains("10 minutes", html);
    }

    [Fact]
    public void Html_escapes_the_service_name()
        => Assert.DoesNotContain("<script>", EmailTemplates.CodeHtml("111111", "<script>x</script>"));
}

public class ResendSenderTests
{
    private static EmailOptions Opts(string key = "re_x", string host = "") =>
        new() { ResendApiKey = key, Host = host, FromAddress = "onboarding@resend.dev", FromName = "Ruxip" };

    [Fact]
    public void Resend_key_alone_counts_as_configured()
    {
        Assert.True(Opts().IsConfigured);
        Assert.True(Opts().UsesResendApi);
        Assert.False(Opts(key: "").IsConfigured);
        Assert.True(Opts(key: "", host: "smtp.x").IsConfigured);
    }

    [Fact]
    public void Payload_has_sender_recipient_and_both_bodies()
    {
        var json = System.Text.Json.JsonDocument.Parse(ResendEmailSender.Payload(Opts(), "a@b.com", "Hi", "text", "<b>html</b>")).RootElement;
        Assert.Equal("Ruxip <onboarding@resend.dev>", json.GetProperty("from").GetString());
        Assert.Equal("a@b.com", json.GetProperty("to")[0].GetString());
        Assert.Equal("text", json.GetProperty("text").GetString());
        Assert.Equal("<b>html</b>", json.GetProperty("html").GetString());
    }

    [Fact]
    public void Plain_emails_have_no_html()
        => Assert.DoesNotContain("\"html\"", ResendEmailSender.Payload(Opts(), "a@b.com", "Hi", "text", null));
}
