using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Ruxip.Server.Auth;

namespace Ruxip.Server.Support;

public sealed class SupportOptions
{
    /// <summary>Where new tickets and user replies are emailed (your own inbox). Empty: no email.</summary>
    public string NotifyEmail { get; set; } = "";

    /// <summary>
    /// The password for /admin/support, where you read and answer tickets. Empty switches the
    /// admin page off. Use a long random value and keep it in user-secrets or an environment
    /// variable (Support__AdminKey), never in appsettings.json.
    /// </summary>
    public string AdminKey { get; set; } = "";

    /// <summary>This server's public address, for links in emails (e.g. https://api.example.com).</summary>
    public string PublicUrl { get; set; } = "";

    /// <summary>The admin page sends its password with every request, so it needs HTTPS outside Development.</summary>
    public bool AllowAdminOverHttp { get; set; }

    /// <summary>Shown in the app's Help panel when something is wrong ("Slow replies today"). Empty: all good.</summary>
    public string StatusMessage { get; set; } = "";
}

/// <summary>
/// "Send us a message" in the app's Help panel, and the small admin page you answer from.
///
/// The app proves ticket ownership with a random support key it keeps on the PC (sent as
/// X-Support-Key), so people who use their own API key and never sign in can still get help.
/// When signed in, the account is attached too and its email is used for replies.
/// </summary>
public static partial class SupportEndpoints
{
    public static void MapSupport(this WebApplication app)
    {
        var options = app.Services.GetRequiredService<SupportOptions>();

        app.MapGet("/v1/status", () => Results.Ok(new
        {
            ok = string.IsNullOrWhiteSpace(options.StatusMessage),
            message = string.IsNullOrWhiteSpace(options.StatusMessage) ? null : options.StatusMessage,
        }));

        // ----- the app -----

        app.MapGet("/v1/support/tickets", (HttpRequest req, SupportStore store, TokenService tokens, RateLimiter limiter) =>
        {
            if (Key(req) is not { } key) return Error(400, "This copy of Ruxip has no support key.");
            if (!limiter.Allow($"support-read:{SupportStore.HashKey(key)}", 120, TimeSpan.FromMinutes(10)))
                return Error(429, "Too many requests. Try again shortly.");
            var tickets = store.ForOwner(key, tokens.Validate(Bearer(req)));
            return Results.Json(new { tickets = tickets.Select(ToJson) });
        });

        app.MapPost("/v1/support/tickets", async (
            HttpRequest req, SupportStore store, TokenService tokens, UserStore users, IEmailSender email, RateLimiter limiter) =>
        {
            if (Key(req) is not { } key) return Error(400, "This copy of Ruxip has no support key.");
            if (!limiter.Allow($"support-new:{SupportStore.HashKey(key)}", 5, TimeSpan.FromHours(1)) ||
                !limiter.Allow($"support-new-ip:{Ip(req)}", 15, TimeSpan.FromHours(1)))
                return Error(429, "You've sent several messages in a short time. Try again in a while.");

            var body = await ReadJson(req);
            var userId = tokens.Validate(Bearer(req));
            var account = userId is null ? null : users.FindById(userId);
            if (account is { IsTrial: true }) account = null;   // a trial has no email to answer
            var replyTo = account?.Email ?? Http.NormalizeEmail(Str(body, "email"));
            if (replyTo is null) return Error(400, "Add your email address so we can reply.");

            try
            {
                var ticket = store.Create(key, account?.Id, replyTo, Str(body, "subject") ?? "", Str(body, "message") ?? "", Str(body, "app"));
                await Notify(email, options, limiter, $"[Ruxip support] {ticket.Id}: {ticket.Subject}",
                    $"New message from {ticket.Email}\n{ticket.AppInfo}\n\n{ticket.Messages[0].Text}\n\n{AdminLink(options, ticket.Id)}");
                return Results.Json(new { ticket = ToJson(ticket) });
            }
            catch (SupportStore.SupportException ex)
            {
                return Error(400, ex.Message);
            }
        });

        app.MapPost("/v1/support/tickets/{id}/messages", async (
            string id, HttpRequest req, SupportStore store, TokenService tokens, IEmailSender email, RateLimiter limiter) =>
        {
            if (Key(req) is not { } key) return Error(400, "This copy of Ruxip has no support key.");
            // Per key AND per address: a made-up key per request must not get round the limit.
            if (!limiter.Allow($"support-reply:{SupportStore.HashKey(key)}", 30, TimeSpan.FromHours(1)) ||
                !limiter.Allow($"support-reply-ip:{Ip(req)}", 60, TimeSpan.FromHours(1)))
                return Error(429, "Too many messages. Try again in a while.");

            var body = await ReadJson(req);
            try
            {
                var ticket = store.AddUserMessage(id, key, tokens.Validate(Bearer(req)), Str(body, "message") ?? "");
                if (ticket is null) return Error(404, "That conversation was not found.");
                await Notify(email, options, limiter, $"[Ruxip support] {ticket.Id}: new reply",
                    $"{ticket.Email} wrote:\n\n{ticket.Messages[^1].Text}\n\n{AdminLink(options, ticket.Id)}");
                return Results.Json(new { ticket = ToJson(ticket) });
            }
            catch (SupportStore.SupportException ex)
            {
                return Error(400, ex.Message);
            }
        });

        app.MapPost("/v1/support/tickets/{id}/read", (string id, HttpRequest req, SupportStore store, TokenService tokens) =>
        {
            if (Key(req) is not { } key) return Error(400, "This copy of Ruxip has no support key.");
            return store.MarkRead(id, key, tokens.Validate(Bearer(req)))
                ? Results.Ok(new { ok = true })
                : Error(404, "That conversation was not found.");
        });

        MapCrashes(app, options);
        MapStats(app, options);

        // ----- the admin page (you) -----

        app.MapGet("/admin/support", (HttpRequest req, SupportStore store) =>
            AdminGate(req, app, options) ?? Html(AdminList(store.All())));

        app.MapGet("/admin/support/{id}", (string id, HttpRequest req, SupportStore store) =>
        {
            if (AdminGate(req, app, options) is { } refused) return refused;
            return store.Find(id) is { } ticket ? Html(AdminTicket(ticket, FormToken(options, ticket.Id))) : Html(Page("Not found", "<p>No such ticket.</p>"), 404);
        });

        app.MapPost("/admin/support/{id}/reply", async (string id, HttpRequest req, SupportStore store, IEmailSender email) =>
        {
            if (AdminGate(req, app, options) is { } refused) return refused;
            var form = await req.ReadFormAsync();
            // A secret only this page knows: stops another website from posting replies with
            // the password the browser remembers (cross-site request forgery).
            if (!FixedEquals(form["token"].ToString(), FormToken(options, id))) return Html(Page("Refused", "<p>That form has expired. Reload the page.</p>"), 400);

            var text = form["message"].ToString();
            var close = form["close"].ToString() == "1";
            var ticket = store.Reply(id, text, close);
            if (ticket is null) return Html(Page("Not found", "<p>No such ticket.</p>"), 404);

            if (!string.IsNullOrWhiteSpace(text) && ticket.Email is { } to)
                await email.SendAsync(to, $"Reply from Ruxip support ({ticket.Id})",
                    $"Hi,\n\n{SupportStore.Clean(text, SupportStore.MaxText)}\n\n" +
                    "To answer, open Ruxip → your name at the bottom left → Help → Get help → Messages.\n\n— Ruxip support");
            return Results.Redirect($"/admin/support/{Uri.EscapeDataString(id)}");
        });
    }

    // ----- JSON for the app -----

    private static object ToJson(SupportTicket t) => new
    {
        id = t.Id,
        subject = t.Subject,
        status = t.Status,
        createdAt = t.CreatedAt,
        updatedAt = t.UpdatedAt,
        unread = t.UnreadByUser,
        messages = t.Messages.Select(m => new { from = m.From, text = m.Text, at = m.At }),
    };

    // ----- admin access -----

    /// <summary>Null when the request may see the admin page; otherwise the refusal to send.</summary>
    /// <summary>Wrong admin keys allowed per address per 15 minutes.</summary>
    public const int MaxAdminFailures = 10;

    private static IResult? AdminGate(HttpRequest req, WebApplication app, SupportOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.AdminKey)) return Results.NotFound();
        if (!req.IsHttps && !app.Environment.IsDevelopment() && !options.AllowAdminOverHttp)
            return Html(Page("HTTPS needed", "<p>Open this page over https.</p>"), 403);

        // Wrong keys are counted per address, and after a few that address waits, right key or
        // not, so the key can't be guessed however long it runs.
        var limiter = req.HttpContext.RequestServices.GetRequiredService<RateLimiter>();
        var failKey = $"admin-fail:{Ip(req)}";
        if (limiter.IsOver(failKey, MaxAdminFailures, TimeSpan.FromMinutes(15)))
            return Results.Text("Too many wrong keys. Try again in 15 minutes.", statusCode: 429);

        var header = req.Headers.Authorization.ToString();
        if (header.StartsWith("Basic ", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                var pair = Encoding.UTF8.GetString(Convert.FromBase64String(header[6..].Trim()));
                var password = pair[(pair.IndexOf(':') + 1)..];
                if (FixedEquals(password, options.AdminKey)) return null;
            }
            catch (FormatException) { }
            limiter.Allow(failKey, MaxAdminFailures, TimeSpan.FromMinutes(15));   // count the miss
        }

        req.HttpContext.Response.Headers.WWWAuthenticate = "Basic realm=\"Ruxip support\", charset=\"UTF-8\"";
        return Results.Text("Sign in with any user name and the admin key.", statusCode: 401);
    }

    private static string FormToken(SupportOptions options, string ticketId) =>
        Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(options.AdminKey), Encoding.UTF8.GetBytes("reply:" + ticketId)));

    private static bool FixedEquals(string? a, string? b) =>
        a is not null && b is not null &&
        CryptographicOperations.FixedTimeEquals(SHA256.HashData(Encoding.UTF8.GetBytes(a)), SHA256.HashData(Encoding.UTF8.GetBytes(b)));

    // ----- admin pages (plain HTML, everything escaped) -----

    private static string AdminList(List<SupportTicket> tickets)
    {
        var rows = new StringBuilder();
        foreach (var t in tickets)
            rows.Append($"<tr class=\"{E(t.Status)}\"><td><a href=\"/admin/support/{E(t.Id)}\">{E(t.Id)}</a></td>" +
                        $"<td>{E(t.Subject)}</td><td>{E(t.Email ?? "")}</td><td>{E(t.Status)}</td>" +
                        $"<td>{t.Messages.Count}</td><td>{t.UpdatedAt:yyyy-MM-dd HH:mm} UTC</td></tr>");
        return Page("Support tickets", "<p class=\"meta\"><a href=\"/admin/crashes\">Crash reports</a></p>" + (
            tickets.Count == 0 ? "<p>No tickets yet.</p>"
            : $"<table><tr><th>Ticket</th><th>Subject</th><th>From</th><th>Status</th><th>Messages</th><th>Updated</th></tr>{rows}</table>"));
    }

    private static string AdminTicket(SupportTicket t, string token)
    {
        var thread = new StringBuilder();
        foreach (var m in t.Messages)
            thread.Append($"<div class=\"msg {E(m.From)}\"><div class=\"who\">{(m.From == "support" ? "You (support)" : E(t.Email ?? "User"))} · {m.At:yyyy-MM-dd HH:mm} UTC</div>" +
                          $"<div class=\"text\">{E(m.Text)}</div></div>");
        return Page($"{t.Id}: {t.Subject}",
            $"<p><a href=\"/admin/support\">← All tickets</a></p>" +
            $"<p class=\"meta\">{E(t.Email ?? "")} · {E(t.Status)} · {E(t.AppInfo ?? "")}</p>{thread}" +
            $"<form method=\"post\" action=\"/admin/support/{E(t.Id)}/reply\">" +
            $"<input type=\"hidden\" name=\"token\" value=\"{E(token)}\">" +
            "<textarea name=\"message\" rows=\"7\" placeholder=\"Your reply (the user gets it in the app and by email)\"></textarea>" +
            "<p><button type=\"submit\">Send reply</button> " +
            "<label><input type=\"checkbox\" name=\"close\" value=\"1\"> Close the ticket</label></p></form>");
    }

    private static string Page(string title, string body) =>
        $$"""
          <!doctype html><html><head><meta charset="utf-8"><title>{{E(title)}}</title>
          <meta name="robots" content="noindex">
          <style>
            body{font-family:Segoe UI,system-ui,sans-serif;max-width:900px;margin:32px auto;padding:0 16px;background:#141816;color:#e8ece9}
            a{color:#5fd39a} table{border-collapse:collapse;width:100%} td,th{padding:8px;border-bottom:1px solid #2c3530;text-align:left}
            tr.closed{opacity:.55} .msg{padding:12px 14px;border-radius:10px;margin:10px 0;background:#1f2622}
            .msg.support{background:#1d3a2b} .who{font-size:12px;opacity:.7;margin-bottom:6px} .text{white-space:pre-wrap}
            .meta{opacity:.7} textarea{width:100%;background:#1f2622;color:inherit;border:1px solid #2c3530;border-radius:8px;padding:10px;font:inherit}
            button{background:#3aa66f;color:#fff;border:0;border-radius:8px;padding:9px 16px;font:inherit;cursor:pointer}
          </style></head><body><h1>{{E(title)}}</h1>{{body}}</body></html>
          """;

    private static string E(string text) => WebUtility.HtmlEncode(text);

    // ----- small helpers -----

    private static string AdminLink(SupportOptions options, string id) =>
        string.IsNullOrWhiteSpace(options.PublicUrl) ? $"Answer at /admin/support/{id}" : $"Answer: {options.PublicUrl.TrimEnd('/')}/admin/support/{id}";

    /// <summary>
    /// Tells you about a new message. At most 60 such emails an hour in total, whoever sends them,
    /// so support traffic can never use up the email quota that sign-in codes depend on. A failed
    /// email never fails the request: the ticket is already saved.
    /// </summary>
    private static async Task Notify(IEmailSender email, SupportOptions options, RateLimiter limiter, string subject, string body)
    {
        if (string.IsNullOrWhiteSpace(options.NotifyEmail)) return;
        if (!limiter.Allow("support-notify-all", 60, TimeSpan.FromHours(1))) return;
        try { await email.SendAsync(options.NotifyEmail, SmtpEmailSender.OneLine(subject), body); }
        catch (Exception) { /* logged by the sender; the ticket is saved either way */ }
    }

    private static string? Key(HttpRequest req)
    {
        var key = req.Headers["X-Support-Key"].ToString();
        return SupportStore.IsValidKey(key) ? key : null;
    }

    private static string? Bearer(HttpRequest req)
    {
        var header = req.Headers.Authorization.ToString();
        return header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? header[7..].Trim() : null;
    }

    private static string Ip(HttpRequest req) => Http.ClientIp(req);   // knows about the website and proxies

    private static async Task<JsonElement> ReadJson(HttpRequest req)
    {
        try { return await JsonSerializer.DeserializeAsync<JsonElement>(req.Body); }
        catch (JsonException) { return default; }
    }

    private static string? Str(JsonElement el, string name) =>
        el.ValueKind == JsonValueKind.Object && el.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static IResult Error(int status, string message) => Results.Json(new { error = new { message } }, statusCode: status);

    private static IResult Html(string html, int status = 200) =>
        Results.Content(html, "text/html; charset=utf-8", Encoding.UTF8, status);
}
