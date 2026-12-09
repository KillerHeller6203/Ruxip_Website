<div align="center">

# Ruxip — Website & Server

**The website and backend for [Ruxip](https://ruxip.site), an AI assistant that runs everyday tasks on your Windows PC from plain language.**

[Website](https://ruxip.site) · [Download](https://ruxip.site/download) · [Pricing](https://ruxip.site/pricing) · [Help](https://ruxip.site/help)

</div>

---

## Overview

Ruxip turns requests like *"set the volume to 30"*, *"sort my Downloads folder by type"* or *"what does this error mean?"* into safe, approved actions on a Windows PC. This repository contains the two pieces that run in the cloud:

| Part | What it does |
|---|---|
| **`web/`** — website | Marketing site, download page, pricing, help, privacy and terms, email sign-in, account page and checkout. |
| **`server/`** — API server | Accounts and email-code sign-in, the AI relay with per-user credits, payments, support tickets, crash reports, release info and usage stats. |

The desktop app lives in its own repository ([Ruxip](https://github.com/KillerHeller6203/Ruxip)); installers are published from [Ruxip-Releases](https://github.com/KillerHeller6203/Ruxip-Releases).

## Architecture

```
 ┌──────────────────┐        ┌───────────────────────┐        ┌──────────────────┐
 │  Ruxip desktop   │ HTTPS  │   Ruxip server        │ HTTPS  │  AI provider     │
 │  app (Windows)   ├───────►│   ASP.NET Core 8      ├───────►│                  │
 └──────────────────┘        │                       │        │                  │
                             │  • sign-in & accounts │        └──────────────────┘
 ┌──────────────────┐        │  • AI relay + credits │        ┌──────────────────┐
 │  Website         │ server │  • payments & webhook ├───────►│  Razorpay        │
 │  Next.js 16      ├───────►│  • support & stats    │        └──────────────────┘
 │  (Vercel)        │ to     │                       │        ┌──────────────────┐
 └──────────────────┘ server └───────────┬───────────┘        │  SMTP (sign-in   │
                                         │                    │  codes)          │
                                ┌────────▼─────────┐          └──────────────────┘
                                │  PostgreSQL      │
                                │  (Supabase)      │
                                └──────────────────┘
```

- **The AI key never leaves the server.** The app sends a conversation; the server adds Ruxip's own instructions, calls the model, and charges the user's credits for what the call really cost.
- **The server uses its own copy of the instructions and tools**, so a modified client can't turn the service into a general-purpose AI, and older apps pick up improved instructions automatically.
- **Credits are reserved before each AI call** and settled afterwards, so parallel requests can't overspend.

## Features

**Website**
- Home, download, pricing, safety, changelog, help, privacy and terms pages
- Passwordless sign-in with a one-time email code, shared with the desktop app
- Account page: today's credits, bought credits, plan status and payment history
- Checkout for credit packs and Pro (UPI, cards and net banking)
- SEO: sitemap, robots, Open Graph and Twitter cards

**Server**
- Email-code sign-in with signed tokens; free trial requests before sign-up
- AI relay with prompt caching, provider fallback and a cheaper model for simple commands
- Credit accounting based on real token usage, with daily free credits and Pro allowances
- Razorpay orders and a verified, idempotent payment webhook
- Support tickets, crash reports, an admin stats page and the latest-release endpoint
- Storage in PostgreSQL, SQLite or JSON files, with row-level security on Supabase

## Tech stack

| Area | Technology |
|---|---|
| Website | Next.js 16, React 19, TypeScript, Tailwind CSS 4, Motion |
| Server | .NET 8, ASP.NET Core minimal APIs |
| Database | PostgreSQL (Supabase) · SQLite · JSON files |
| AI | Hosted large language model, with an optional backup provider |
| Payments | Razorpay |
| Email | Any SMTP provider |
| Hosting | Vercel (website), Render (server, Docker) |
| CI | GitHub Actions |

## Repository layout

```
ruxip-web/
├── web/                     Next.js website
│   ├── app/                 pages and API routes (sign-in, billing, account)
│   ├── components/          UI components
│   └── lib/                 site config, prices, helpers
├── server/
│   ├── Ruxip.Server/        ASP.NET Core API
│   └── Ruxip.Server.Tests/  xUnit tests
├── docs/OPERATIONS.md       configuration, payments, credits, database and deployment details
└── .github/workflows/       CI
```

## Getting started

### Prerequisites

- [.NET 8 SDK](https://dotnet.microsoft.com/download)
- [Node.js 20+](https://nodejs.org)
- The app repository cloned **next to** this one (the server reuses its AI code):

```
Projects/
├── ai-windows-helper/   desktop app (Ruxip)
└── ruxip-web/           this repository
```

### Run the server (port 5080)

Without email configured, sign-in codes are printed to the console.

```bash
cd server/Ruxip.Server
dotnet user-secrets set "Server:WebsiteSecret" "a-long-random-string"
dotnet run --urls http://localhost:5080
```

### Run the website (port 3000)

```bash
cd web
cp .env.example .env.local    # set RUXIP_SITE_SECRET to the same secret as the server
npm install
npm run dev
```

## Configuration

Settings are read from `appsettings.json`, user secrets and environment variables (`Section__Key`, e.g. `Server__Database`). Never commit real secrets.

| Setting | Purpose |
|---|---|
| `Server__WebsiteSecret` | Shared secret between website and server |
| `Server__SigningKey` | Key for sign-in tokens; set it so restarts don't sign everyone out |
| `Server__Database`, `Server__PostgresUrl` | Storage (`postgres`, `sqlite` or `json`) |
| `Email__Host`, `Email__Port`, `Email__Username`, `Email__Password`, `Email__FromAddress` | SMTP for sign-in codes |
| `Billing__KeyId`, `Billing__KeySecret`, `Billing__WebhookSecret` | Razorpay |
| `Download__Version`, `Download__Sha256` | Latest installer the app offers as an update |
| `Support__AdminKey` | Unlocks `/admin/support` and `/admin/stats` |

**Website (`web/.env.local` or Vercel):** `NEXT_PUBLIC_SITE_URL`, `NEXT_PUBLIC_APP_VERSION`, `RUXIP_API_URL`, `RUXIP_SITE_SECRET`.

See **[docs/OPERATIONS.md](docs/OPERATIONS.md)** for payments, credits, database setup and the go-live checklist.

## Testing

```bash
cd server && dotnet test Ruxip.Server.Tests   # server
cd web && npm test                            # website helpers
```

CI runs both on every push.

## Deployment

- **Website:** Vercel, with `web` as the root directory.
- **Server:** Docker (`server/Dockerfile.render`) on Render or any .NET 8 host, with PostgreSQL and HTTPS. Build from the folder that holds both repositories.

## Security

- Secrets live only in environment variables or user secrets, never in the repository.
- The AI key, payment keys and signing key stay on the server.
- Payments are confirmed by a signed Razorpay webhook, not by the browser.

Found a security issue? Please email **support@ruxip.site** instead of opening a public issue.

## License

- **Website (`web/`):** open source under the [MIT License](web/LICENSE). You're welcome to learn from it and reuse it.
- **Server (`server/`) and everything else:** copyright © 2026 Sounak Dutta, **all rights reserved**. See [LICENSE](LICENSE).

The Ruxip name and logo are not covered by the MIT License: please don't use them for your own product.

## Contact

**Sounak Dutta** · [support@ruxip.site](mailto:support@ruxip.site) · [ruxip.site](https://ruxip.site)
