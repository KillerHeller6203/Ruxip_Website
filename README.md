# Ruxip web

The website and the server for Ruxip, kept apart from the desktop app.

```
ruxip-web/
  web/      the website (Next.js): home, download, pricing, safety, changelog, help,
            privacy, terms, sign-in, account and Pro checkout
  server/   the Ruxip server (ASP.NET): accounts and email-code sign-in, the AI relay with
            daily allowances, Pro payments through Razorpay, support tickets, crash reports
```

The server reuses the AI code from the app, so it expects the app repo next to this one:

```
Projects/
  ai-windows-helper/   the desktop app
  ruxip-web/           this repo
```

(Somewhere else? Build the server with `-p:RuxipCoreProject=path\to\AiWindowsHelper.Core.csproj`.)

## Run it locally

Server (port 5080). Without email set up, sign-in codes are printed in its window:

```
cd server/Ruxip.Server
dotnet user-secrets set "Server:WebsiteSecret" "pick-a-long-random-string"
dotnet run --urls http://localhost:5080
```

Website (port 3000):

```
cd web
copy .env.example .env.local     (then put the same secret in RUXIP_SITE_SECRET)
npm install
npm run dev
```

To make the app's **Sign in** open the website, set `Server:WebsiteUrl` to `http://localhost:3000`.

## Payments (Razorpay)

1. Create a Razorpay account and get **test** keys (Settings → API keys).
2. `dotnet user-secrets set "Billing:KeyId" "rzp_test_..."` and `"Billing:KeySecret" "..."`.
3. Add a webhook in Razorpay pointing to `https://<server>/v1/billing/webhook` for
   `payment.captured` and `order.paid`, and set `Billing:WebhookSecret` to its secret.
4. Prices are in `server/Ruxip.Server/appsettings.json` (paise) and shown from `web/lib/site.ts`
   (rupees). Keep them the same — the server's price is the one that's charged.

Pro is paid for a month or a year at a time and doesn't renew automatically.

## Before going live

- Real email (SMTP) for sign-in codes — the server refuses to start in Production without it.
- Swap the JSON user and order files for a database once there are real users.
- Have a lawyer read `web/app/privacy` and `web/app/terms`; set the refund policy you want.
- Host: the website on Vercel (or any Node host), the server on any .NET 8 host, both on HTTPS.
