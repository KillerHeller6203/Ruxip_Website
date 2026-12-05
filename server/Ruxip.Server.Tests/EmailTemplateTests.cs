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
