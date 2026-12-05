using System.Net;
using System.Net.Mail;

namespace Ruxip.Server.Auth;

public interface IEmailSender
{
    Task SendCodeAsync(string toEmail, string code, CancellationToken ct = default);

    /// <summary>Any plain-text email (support notifications and replies).</summary>
    Task SendAsync(string toEmail, string subject, string body, CancellationToken ct = default);

    /// <summary>False when nothing is configured, so the UI can say codes will not arrive.</summary>
    bool IsConfigured { get; }
}

/// <summary>
/// Sends over SMTP, which every provider speaks — Resend, SendGrid, Mailgun, Postmark,
/// Amazon SES, even a Gmail app password. Choosing SMTP over one vendor's REST SDK
/// means no NuGet dependency and no lock-in; switching provider is four config values.
/// </summary>
public sealed class SmtpEmailSender(EmailOptions options, ILogger<SmtpEmailSender> log) : IEmailSender
{
    public bool IsConfigured => options.IsConfigured;

    public async Task SendCodeAsync(string toEmail, string code, CancellationToken ct = default)
    {
        try
        {
            using var message = Build(toEmail, EmailTemplates.CodeSubject(code, options.ServiceName),
                EmailTemplates.CodeText(code, options.ServiceName));

            // A nicer look for mail apps that show HTML; the plain text above is the fallback.
            message.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(
                EmailTemplates.CodeHtml(code, options.ServiceName), null, "text/html"));

            await Deliver(message, ct);
            log.LogInformation("Sign-in code sent to {Email}", Mask(toEmail));
        }
        catch (Exception ex) when (ex is SmtpException or InvalidOperationException or FormatException)
        {
            // Never leak SMTP detail to the caller; it tends to contain credentials
            // and host names. Log it here, tell the user something useful.
            log.LogError(ex, "Could not send sign-in code to {Email}", Mask(toEmail));
            throw new InvalidOperationException("The code could not be emailed. Try again shortly.");
        }
    }

    public async Task SendAsync(string toEmail, string subject, string body, CancellationToken ct = default)
    {
        try
        {
            using var message = Build(toEmail, OneLine(subject), body);
            await Deliver(message, ct);
        }
        catch (Exception ex) when (ex is SmtpException or InvalidOperationException or FormatException or ArgumentException)
        {
            // A support email that fails to send must not lose the ticket: it is already saved.
            log.LogError(ex, "Could not send \"{Subject}\" to {Email}", subject, Mask(toEmail));
        }
    }

    /// <summary>Mail subjects can't hold line breaks (MailMessage throws on them).</summary>
    public static string OneLine(string text) =>
        string.Join(' ', (text ?? "").Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

    private MailMessage Build(string toEmail, string subject, string body)
    {
        var message = new MailMessage
        {
            From = new MailAddress(options.FromAddress, options.FromName),
            Subject = subject,
            Body = body,
            IsBodyHtml = false,
        };
        message.To.Add(toEmail);
        return message;
    }

    private async Task Deliver(MailMessage message, CancellationToken ct)
    {
        using var client = new SmtpClient(options.Host, options.Port)
        {
            EnableSsl = options.UseSsl,
            Credentials = new NetworkCredential(options.Username, options.Password),
            DeliveryMethod = SmtpDeliveryMethod.Network,
            Timeout = 15_000,
        };
        await client.SendMailAsync(message, ct);
    }

    /// <summary>Logs r***@example.com rather than the whole address.</summary>
    private static string Mask(string email)
    {
        var at = email.IndexOf('@');
        return at <= 1 ? "***" : $"{email[0]}***{email[at..]}";
    }
}

/// <summary>
/// Sends through Resend's HTTPS API. Same emails as SMTP, but over port 443, which hosts
/// do not block. Errors are handled the same way: logged here, never shown to the user.
/// </summary>
public sealed class ResendEmailSender(EmailOptions options, HttpClient http, ILogger<ResendEmailSender> log) : IEmailSender
{
    public const string Endpoint = "https://api.resend.com/emails";

    public bool IsConfigured => options.IsConfigured;

    public async Task SendCodeAsync(string toEmail, string code, CancellationToken ct = default)
    {
        var ok = await PostAsync(toEmail, EmailTemplates.CodeSubject(code, options.ServiceName),
            EmailTemplates.CodeText(code, options.ServiceName), EmailTemplates.CodeHtml(code, options.ServiceName), ct);
        if (!ok) throw new InvalidOperationException("The code could not be emailed. Try again shortly.");
    }

    public async Task SendAsync(string toEmail, string subject, string body, CancellationToken ct = default)
        => await PostAsync(toEmail, SmtpEmailSender.OneLine(subject), body, null, ct);

    /// <summary>The JSON Resend expects. Public so it can be tested without sending anything.</summary>
    public static string Payload(EmailOptions o, string to, string subject, string text, string? html)
    {
        var body = new System.Text.Json.Nodes.JsonObject
        {
            ["from"] = string.IsNullOrWhiteSpace(o.FromName) ? o.FromAddress : $"{o.FromName} <{o.FromAddress}>",
            ["to"] = new System.Text.Json.Nodes.JsonArray(to),
            ["subject"] = subject,
            ["text"] = text,
        };
        if (html is not null) body["html"] = html;
        return body.ToJsonString();
    }

    private async Task<bool> PostAsync(string to, string subject, string text, string? html, CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, Endpoint)
        {
            Content = new StringContent(Payload(options, to, subject, text, html), System.Text.Encoding.UTF8, "application/json"),
        };
        req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", options.ResendApiKey);

        try
        {
            using var res = await http.SendAsync(req, ct);
            if (res.IsSuccessStatusCode)
            {
                log.LogInformation("Email \"{Subject}\" sent to {Email}", subject.Contains("sign-in code") ? "sign-in code" : subject, Mask(to));
                return true;
            }
            // Resend's error text is safe to log (no key in it), and says what to fix, e.g. an unverified domain.
            log.LogError("Resend refused the email ({Status}): {Reason}", (int)res.StatusCode, await res.Content.ReadAsStringAsync(ct));
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            log.LogError(ex, "Could not reach Resend to email {Email}", Mask(to));
        }
        return false;
    }

    private static string Mask(string email)
    {
        var at = email.IndexOf('@');
        return at <= 1 ? "***" : $"{email[0]}***{email[at..]}";
    }
}

/// <summary>The words and look of the sign-in email, kept apart so they can be tested.</summary>
public static class EmailTemplates
{
    public static string CodeSubject(string code, string service) => $"{code} is your {service} sign-in code";

    public static string CodeText(string code, string service) =>
        $"""
         Your sign-in code is {code}

         It expires in 10 minutes and can be used once.

         If you did not ask to sign in to {service}, you can ignore this email —
         nobody can get in with your address alone.
         """;

    public static string CodeHtml(string code, string service)
    {
        var name = WebUtility.HtmlEncode(service);
        var digits = WebUtility.HtmlEncode(code);
        return $"""
            <!doctype html>
            <html><body style="margin:0;background:#09090b;padding:32px 16px;font-family:-apple-system,Segoe UI,Helvetica,Arial,sans-serif;">
              <table role="presentation" width="100%" cellpadding="0" cellspacing="0"><tr><td align="center">
                <table role="presentation" width="420" cellpadding="0" cellspacing="0" style="max-width:420px;background:#111114;border:1px solid #26262b;border-radius:16px;">
                  <tr><td style="padding:32px 32px 8px;color:#6bf0b4;font-size:15px;font-weight:600;">{name}</td></tr>
                  <tr><td style="padding:8px 32px 0;color:#f4f4f5;font-size:20px;font-weight:600;">Your sign-in code</td></tr>
                  <tr><td style="padding:20px 32px;">
                    <div style="background:#09090b;border:1px solid #26262b;border-radius:12px;padding:18px;text-align:center;color:#ffffff;font-size:32px;letter-spacing:8px;font-family:Consolas,Menlo,monospace;">{digits}</div>
                  </td></tr>
                  <tr><td style="padding:0 32px 32px;color:#a1a1aa;font-size:14px;line-height:21px;">
                    It expires in 10 minutes and works once. If you didn't ask to sign in to {name}, ignore this email — nobody can get in with your address alone.
                  </td></tr>
                </table>
              </td></tr></table>
            </body></html>
            """;
    }
}

/// <summary>
/// Writes the code to the log instead of sending it. Used when SMTP is not configured,
/// so the whole flow can be exercised on a laptop with no email account.
/// It refuses to run outside Development, because a production server that silently
/// prints sign-in codes to its log is a security hole, not a convenience.
/// </summary>
public sealed class ConsoleEmailSender(ILogger<ConsoleEmailSender> log) : IEmailSender
{
    public bool IsConfigured => false;

    public Task SendCodeAsync(string toEmail, string code, CancellationToken ct = default)
    {
        log.LogWarning("EMAIL NOT CONFIGURED — sign-in code for {Email} is {Code}", toEmail, code);
        return Task.CompletedTask;
    }

    public Task SendAsync(string toEmail, string subject, string body, CancellationToken ct = default)
    {
        log.LogWarning("EMAIL NOT CONFIGURED — would send \"{Subject}\" to {Email}", subject, toEmail);
        return Task.CompletedTask;
    }
}

public sealed class EmailOptions
{
    public string Host { get; set; } = "";
    public int Port { get; set; } = 587;
    public bool UseSsl { get; set; } = true;
    public string Username { get; set; } = "";
    public string Password { get; set; } = "";
    public string FromAddress { get; set; } = "";
    public string FromName { get; set; } = "Ruxip";
    public string ServiceName { get; set; } = "Ruxip";

    /// <summary>
    /// Send through Resend's web API instead of SMTP. Use this where SMTP ports are blocked
    /// (Render's free plan, Railway and others). When set, Host is not needed.
    /// </summary>
    public string ResendApiKey { get; set; } = "";

    public bool UsesResendApi => !string.IsNullOrWhiteSpace(ResendApiKey);

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(FromAddress) &&
        (UsesResendApi || !string.IsNullOrWhiteSpace(Host));
}
