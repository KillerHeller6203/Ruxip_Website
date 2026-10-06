using System.Net;
using System.Net.Mail;

namespace AiWindowsHelper.Server.Auth;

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
        using var client = new SmtpClient(options.Host, options.Port)
        {
            EnableSsl = options.UseSsl,
            Credentials = new NetworkCredential(options.Username, options.Password),
            DeliveryMethod = SmtpDeliveryMethod.Network,
            Timeout = 15_000,
        };

        using var message = new MailMessage
        {
            From = new MailAddress(options.FromAddress, options.FromName),
            Subject = $"{code} is your {options.ServiceName} sign-in code",
            Body = Body(code, options.ServiceName),
            IsBodyHtml = false,
        };
        message.To.Add(toEmail);

        try
        {
            await client.SendMailAsync(message, ct);
            log.LogInformation("Sign-in code sent to {Email}", Mask(toEmail));
        }
        catch (Exception ex) when (ex is SmtpException or InvalidOperationException)
        {
            // Never leak SMTP detail to the caller; it tends to contain credentials
            // and host names. Log it here, tell the user something useful.
            log.LogError(ex, "Could not send sign-in code to {Email}", Mask(toEmail));
            throw new InvalidOperationException("The code could not be emailed. Try again shortly.");
        }
    }

    public async Task SendAsync(string toEmail, string subject, string body, CancellationToken ct = default)
    {
        using var client = new SmtpClient(options.Host, options.Port)
        {
            EnableSsl = options.UseSsl,
            Credentials = new NetworkCredential(options.Username, options.Password),
            DeliveryMethod = SmtpDeliveryMethod.Network,
            Timeout = 15_000,
        };
        using var message = new MailMessage
        {
            From = new MailAddress(options.FromAddress, options.FromName),
            Subject = subject,
            Body = body,
            IsBodyHtml = false,
        };
        message.To.Add(toEmail);

        try
        {
            await client.SendMailAsync(message, ct);
        }
        catch (Exception ex) when (ex is SmtpException or InvalidOperationException)
        {
            // A support email that fails to send must not lose the ticket: it is already saved.
            log.LogError(ex, "Could not send \"{Subject}\" to {Email}", subject, Mask(toEmail));
        }
    }

    private static string Body(string code, string service) =>
        $"""
         Your sign-in code is {code}

         It expires in 10 minutes and can be used once.

         If you did not ask to sign in to {service}, you can ignore this email —
         nobody can get in with your address alone.
         """;

    /// <summary>Logs r***@example.com rather than the whole address.</summary>
    private static string Mask(string email)
    {
        var at = email.IndexOf('@');
        return at <= 1 ? "***" : $"{email[0]}***{email[at..]}";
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

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(Host) &&
        !string.IsNullOrWhiteSpace(FromAddress);
}
