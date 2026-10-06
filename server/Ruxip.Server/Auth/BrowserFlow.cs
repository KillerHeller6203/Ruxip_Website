using System.Collections.Concurrent;
using System.Net;
using System.Security.Cryptography;

namespace AiWindowsHelper.Server.Auth;

/// <summary>
/// The browser half of sign-in: the pages the user sees, and the short-lived codes
/// that get swapped for a token once they are back in the app.
/// </summary>
public sealed class BrowserFlow(TimeSpan codeLifetime)
{
    private sealed record Pending(string UserId, string State, DateTimeOffset Expires);

    private readonly ConcurrentDictionary<string, Pending> _codes = new(StringComparer.Ordinal);

    /// <summary>Mints the one-time code the app will exchange for a token.</summary>
    public string IssueCode(string userId, string state)
    {
        var code = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        _codes[code] = new Pending(userId, state, DateTimeOffset.UtcNow.Add(codeLifetime));
        return code;
    }

    /// <summary>
    /// Single use, short lived, and the state must match what the app generated.
    /// Returns the user id, or null if anything is off.
    ///
    /// The code is only consumed on success. Removing it first meant a request with
    /// the wrong state burned a valid pending sign-in — so anyone who glimpsed the
    /// code in the redirect URL could stop the real user getting in. State is 32
    /// random bytes, so leaving the code alive for its five minutes costs nothing.
    /// </summary>
    public string? RedeemCode(string? code, string? state)
    {
        if (string.IsNullOrWhiteSpace(code) || !_codes.TryGetValue(code, out var pending))
            return null;

        if (pending.Expires < DateTimeOffset.UtcNow)
        {
            _codes.TryRemove(code, out _);
            return null;
        }

        if (!CryptographicOperations.FixedTimeEquals(
                System.Text.Encoding.UTF8.GetBytes(pending.State),
                System.Text.Encoding.UTF8.GetBytes(state ?? "")))
            return null;

        _codes.TryRemove(code, out _);
        return pending.UserId;
    }

    public void Sweep()
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var (key, pending) in _codes)
            if (pending.Expires < now)
                _codes.TryRemove(key, out _);
    }

    /// <summary>
    /// Only loopback addresses are accepted as a redirect target.
    ///
    /// Without this check the endpoint is an open redirect: anyone could send a victim
    /// to /auth/browser/start?redirect_uri=https://attacker.example and collect a
    /// sign-in code. The app's listener is always on 127.0.0.1, so nothing else is
    /// ever legitimate.
    /// </summary>
    public static bool IsLoopbackRedirect(string? redirectUri)
    {
        if (!Uri.TryCreate(redirectUri, UriKind.Absolute, out var uri)) return false;
        if (uri.Scheme != Uri.UriSchemeHttp) return false;
        if (!string.IsNullOrEmpty(uri.UserInfo)) return false;

        return uri.Host is "127.0.0.1" or "localhost" or "[::1]" or "::1";
    }

    // ---------- pages ----------

    public static string EmailPage(string serviceName, string redirectUri, string state, string? error = null) =>
        Page(serviceName, $"""
            <h1>Sign in to {H(serviceName)}</h1>
            <p class="sub">We'll email you a six-digit code. No password needed.</p>
            {ErrorBlock(error)}
            <form method="post" action="/v1/auth/browser/submit">
              <input type="hidden" name="redirect_uri" value="{H(redirectUri)}">
              <input type="hidden" name="state" value="{H(state)}">
              <label for="email">Email address</label>
              <input id="email" name="email" type="email" required autofocus autocomplete="email"
                     placeholder="you@example.com">
              <button type="submit">Send me a code</button>
            </form>
            """);

    public static string CodePage(string serviceName, string email, string redirectUri, string state,
                                  string? error = null, string? devCode = null) =>
        Page(serviceName, $"""
            <h1>Check your email</h1>
            <p class="sub">We sent a code to <strong>{H(email)}</strong>. It expires in 10 minutes.</p>
            {ErrorBlock(error)}
            {(devCode is null ? "" : $"""<div class="dev">Email is not configured on this server, so here is the code: <strong>{H(devCode)}</strong></div>""")}
            <form method="post" action="/v1/auth/browser/verify">
              <input type="hidden" name="redirect_uri" value="{H(redirectUri)}">
              <input type="hidden" name="state" value="{H(state)}">
              <input type="hidden" name="email" value="{H(email)}">
              <label for="code">Six-digit code</label>
              <input id="code" name="code" inputmode="numeric" pattern="[0-9]*" maxlength="6" required
                     autofocus autocomplete="one-time-code" placeholder="000000">
              <button type="submit">Sign in</button>
            </form>
            """);

    public static string DonePage(string serviceName) =>
        Page(serviceName, """
            <h1>You're signed in</h1>
            <p class="sub">You can close this tab and go back to the app.</p>
            """);

    public static string ErrorPage(string serviceName, string message) =>
        Page(serviceName, $"""
            <h1>Sign-in could not continue</h1>
            <p class="sub">{H(message)}</p>
            """);

    private static string ErrorBlock(string? error) =>
        error is null ? "" : $"""<div class="err">{H(error)}</div>""";

    /// <summary>
    /// Kept out of the interpolated string below: CSS is mostly braces, and escaping
    /// every one of them as {{ }} makes it unreadable and unmaintainable.
    /// </summary>
    private const string Css = """
          :root { color-scheme: light dark; }
          * { box-sizing: border-box; }
          body { font-family: system-ui, "Segoe UI", sans-serif; background:#faf9f5; color:#1f1e1d;
                 display:flex; align-items:center; justify-content:center; min-height:100vh; margin:0; padding:24px; }
          .card { width:100%; max-width:26rem; background:#fff; border:1px solid #e3e0d8;
                  border-radius:14px; padding:32px; }
          h1 { font-size:1.3rem; margin:0 0 .4rem; }
          .sub { color:#5b5953; margin:0 0 1.4rem; font-size:.93rem; line-height:1.5; }
          label { display:block; font-size:.82rem; color:#5b5953; margin-bottom:.4rem; }
          input { width:100%; padding:11px 13px; font-size:1rem; border:1px solid #d9d5cb;
                  border-radius:9px; background:#fff; color:#1f1e1d; margin-bottom:1.1rem; }
          input:focus { outline:2px solid #c15f3c; outline-offset:1px; border-color:#c15f3c; }
          button { width:100%; padding:11px; font-size:.97rem; font-weight:600; border:0;
                   border-radius:9px; background:#c15f3c; color:#fff; cursor:pointer; }
          button:hover { background:#a94f2f; }
          .err { background:#fbecea; border:1px solid #e3b5af; color:#9b2c22; padding:10px 13px;
                 border-radius:9px; font-size:.88rem; margin-bottom:1.1rem; }
          .dev { background:#fdf6e6; border:1px solid #dcb65a; color:#6b5312; padding:10px 13px;
                 border-radius:9px; font-size:.88rem; margin-bottom:1.1rem; }
          @media (prefers-color-scheme: dark) {
            body { background:#1a1c1f; color:#edeeef; }
            .card { background:#25292e; border-color:#32373e; }
            .sub, label { color:#a6acb4; }
            input { background:#1a1c1f; border-color:#32373e; color:#edeeef; }
            button { background:#d97757; }
          }
        """;

    private static string Page(string serviceName, string inner) => $"""
        <!doctype html>
        <html lang="en"><head>
        <meta charset="utf-8">
        <meta name="viewport" content="width=device-width,initial-scale=1">
        <title>{H(serviceName)}</title>
        <style>
        {Css}
        </style></head>
        <body><div class="card">{inner}</div></body></html>
        """;

    private static string H(string? s) => WebUtility.HtmlEncode(s ?? "");
}
