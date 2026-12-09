# Ruxip web: operations guide

How to configure, run and deploy the website and the server. For an overview, see the [README](../README.md).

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

## Credits, free tries and the numbers page

- **Credits.** Every request is charged in credits for what it really cost: new prompt tokens, cached
  ones (Ruxip's instructions are marked for Anthropic's prompt cache), reply tokens and pictures, each
  at its model's price (`Server:Pricing`). One credit is `Server:CreditMicroUsd` of AI cost ($0.005).
  Each account gets `Server:DailyCredits` a day (Pro: `Server:ProDailyCredits`), used first; then
  bought credits (`Billing:Packs`, valid a year). **Check `Server:Pricing` against the providers'
  price pages**: it decides what a credit buys and what free users can cost you.
- **Profit.** A credit costs about ₹0.48 of AI (at ₹95 to the dollar), so the packs sell credits at
  ₹1.11–1.41 each. Even if every credit is used, after Razorpay's 2.36% and 18% GST each pack keeps
  roughly half its price (small 59%, medium 54%, large 48%), and Pro monthly at 20 a day keeps 31%.
  A free user costs at most about ₹71 a month. If you change a price, a pack size or the daily
  credits, keep each pack at 1.8× its AI cost or more and Pro above its cost at full use;
  `PricingProfitTests` checks this.
- **Free tries.** A new PC can make `Server:TrialRequests` requests (5) before signing up
  (`POST /v1/auth/trial`), limited to `Server:TrialsPerIpPerDay` new trials per address.
- **Numbers.** `/admin/stats` (same key as `/admin/support`): requests, AI cost, cost per active user,
  trials → sign-ups, sales, and, from apps whose users agreed, how much was done without the AI and
  which actions fail most.

## Tests

```
cd web && npm test            # website helpers (prices, changelog, errors)
cd server && dotnet test      # server (includes the SQLite database tests)
```

GitHub Actions runs both on every push (`.github/workflows/ci.yml`). The server job also checks
out the app repo for Core; if that repo is private, add a repository secret `APP_REPO_TOKEN`.

## Database

By default users, orders and tickets live in JSON files. Set `Server:Database` to `sqlite` to keep
them in one database file (`data/ruxip.db`) instead. The first start copies what's in the old files.

**On a host whose disk doesn't last (Render's free plan wipes it on every deploy and sleep), use
Postgres:**

1. Make a free Postgres database (Neon or Supabase; Render's own free Postgres is deleted after a
   while) and copy its URL (`postgres://user:password@host/db?sslmode=require`).
2. On the server host set `Server__Database=postgres` and `Server__PostgresUrl=<that URL>`.
3. Set `Server__SigningKey` to the output of `openssl rand -base64 64`. Without it the signing key
   lives on the wiped disk and every restart signs everyone out.

**With Supabase:**

- In the project, click **Connect** and copy the **Session pooler** string (port 5432,
  `postgresql://postgres.<project-ref>:<password>@aws-0-<region>.pooler.supabase.com:5432/postgres`).
  Not the direct one: that is IPv6 only, and hosts like Render can't reach it.
  Not the transaction pooler (6543) either: the server keeps a few long connections, which is
  what session mode is for. The server caps itself at 10 connections on Supabase's pooler.
- Pick the region nearest your server (Mumbai, `ap-south-1`, for India).
- The server turns on row level security for each of its tables and takes back the `anon`,
  `authenticated` and `service_role` grants, so Supabase's public Data API can't read or change
  accounts. The server's own login (the table owner) is not affected. You don't use the Data API,
  so you can also switch it off: Project Settings → Data API.
- The free plan pauses a project after a week with little database use (a live server keeps it
  busy) and has no automatic backups. Until you move to Pro, back up yourself now and then:
  `pg_dump "<session pooler URL>" -t 'ruxip_*' > ruxip-backup.sql`.

Each store is a `ruxip_<name>` table of (key, json), made on first start. Only rows that changed are
written. One server instance at a time: records are cached in memory.

## Deploy

`server/Dockerfile` builds the server (see the top of the file for the commands; run them from the
folder that holds both repos). Keep `/data` on a volume. The website deploys as a normal Next.js app.

## Before going live

- Real email (SMTP) for sign-in codes — the server refuses to start in Production without it.
- Switch `Server:Database` to `postgres` (or `sqlite` on a persistent disk, and back up `data/ruxip.db`),
  and set `Server:SigningKey`.
- Have a lawyer read `web/app/privacy` and `web/app/terms`; set the refund policy you want.
- Host: the website on Vercel (or any Node host), the server on any .NET 8 host, both on HTTPS.
