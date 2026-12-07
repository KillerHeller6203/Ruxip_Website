// Everything that changes between environments or launches lives here, so pages never
// hard-code a price, a link or a version.

export const site = {
  name: "Ruxip",
  tagline: "Your Windows, handled.",
  description:
    "Ruxip is a helper for your PC that understands plain words, in your own language. Ask it to fix the Wi-Fi, free up space or find a lost photo. You see every step first, and you can undo it after.",
  // Your own address. On Vercel, falls back to the project's production address, so link
  // previews work even before this is set.
  url: process.env.NEXT_PUBLIC_SITE_URL
    ?? (process.env.VERCEL_PROJECT_PRODUCTION_URL ? `https://${process.env.VERCEL_PROJECT_PRODUCTION_URL}` : "http://localhost:3000"),
  // The Ruxip server (accounts, plans, the AI relay). The browser never calls it directly
  // for sign-in: /api/session does, so the token stays in an httpOnly cookie.
  apiUrl: process.env.RUXIP_API_URL ?? "http://localhost:5080",
  supportEmail: "support.ruxip.app@gmail.com",
  download: {
    version: process.env.NEXT_PUBLIC_APP_VERSION ?? "0.1.0",
    // The newest RuxipSetup.exe from the public releases repo. "latest" means this link never
    // changes when a new version is published. Set NEXT_PUBLIC_DOWNLOAD_URL to "" to switch
    // the button back to "coming soon".
    url: process.env.NEXT_PUBLIC_DOWNLOAD_URL ?? "https://github.com/KillerHeller6203/Ruxip-Releases/releases/latest/download/RuxipSetup.exe",
    size: "71 MB",
    requirements: ["Windows 10 (version 1809 or later) or Windows 11", "64-bit (x64)", "Internet connection for the AI"],
  },
  stats: [
    // 163 kinds of action + 120 Windows settings + 20 PC readouts (the settings and readouts each
    // go through one action, so those two aren't counted twice): 303. Shown as "300+".
    { value: "300", suffix: "+", label: "things it can do on your PC" },
    { value: "35", label: "languages, from Bengali to Swahili" },
    { value: "4", suffix: " GB", label: "of RAM is enough. Works on older PCs too" },
  ],
};

export type Plan = {
  id: "free" | "pro";
  name: string;
  monthly: number;
  yearly: number;
  blurb: string;
  features: string[];
  cta: string;
  highlight?: boolean;
};

// Credits: what requests cost. One credit is a fixed slice of real AI cost on the server, and a
// simple request is about 1–2 credits. Keep these the same as the server's Server:DailyCredits and
// Server:ProDailyCredits (appsettings.json); the server's numbers are the ones that count.
export const credits = { free: 5, pro: 20, perSimpleRequest: "1–2" };

export type Pack = { id: "small" | "medium" | "large"; credits: number; price: number; note?: string };

// Credit packs: bought once, used after the day's free (or Pro) credits, valid for a year. Same as
// the server's Billing:Packs (the server's price is the one charged).
export const packs: Pack[] = [
  { id: "small", credits: 70, price: 99 },
  { id: "medium", credits: 200, price: 249 },
  { id: "large", credits: 450, price: 499, note: "Best value" },
];

// Prices in rupees. Change them here; the pricing page, the account page and the
// checkout all read from this list (the server checks the amount again before charging).
export const plans: Plan[] = [
  {
    id: "free",
    name: "Free",
    monthly: 0,
    yearly: 0,
    blurb: "Everything Ruxip can do, with free credits every day.",
    features: [
      "Change settings, files and apps from chat",
      "Approval before every change, undo after",
      "Schedules, voice and memory",
      "35 languages",
      `${credits.free} free credits every day`,
    ],
    cta: "Download free",
  },
  {
    id: "pro",
    name: "Pro",
    monthly: 499,
    yearly: 4990,
    blurb: "For people who use Ruxip every day.",
    features: [
      "Everything in Free",
      `${credits.pro} credits every day (${credits.pro / credits.free}× Free)`,
      "Early access to new features",
      "Priority help by email",
    ],
    cta: "Go Pro",
    highlight: true,
  },
];

export const nav = [
  { href: "/#features", label: "Features" },
  { href: "/safety", label: "Safety" },
  { href: "/pricing", label: "Pricing" },
  { href: "/changelog", label: "Changelog" },
  { href: "/help", label: "Help" },
];

export const footer = [
  { title: "Product", links: [["Features", "/#features"], ["Pricing", "/pricing"], ["Download", "/download"], ["Changelog", "/changelog"]] },
  { title: "Trust", links: [["Safety", "/safety"], ["Privacy", "/privacy"], ["Terms", "/terms"]] },
  { title: "Help", links: [["Help centre", "/help"], ["Contact", "mailto:support.ruxip.app@gmail.com"], ["Account", "/account"]] },
] as const;

export const inr = (n: number) =>
  n === 0 ? "₹0" : "₹" + n.toLocaleString("en-IN", { maximumFractionDigits: 0 });
