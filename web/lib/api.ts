import "server-only";
import { cookies, headers as requestHeaders } from "next/headers";
import { site } from "./site";

export const SESSION_COOKIE = "rx_session";

export type Me = {
  email: string;
  createdAt: string;
  plan: "free" | "pro";
  planUntil: string | null;
  /** Today's free (or Pro) credits, and how many of them are used ("2.5"). */
  dailyCredits: number;
  dailyCreditsUsed: string;
  /** Bought credits left ("120", "0") and when they run out. */
  credits: string;
  creditsExpireAt: string | null;
  /** period: "monthly" | "yearly" for Pro, "credits" for a pack (then credits says how many). */
  payments: { date: string; amount: number; period: string; credits?: number; id: string }[];
};

/**
 * Calls the Ruxip server from the website's own server. The browser never sees the
 * server's address or the session token: the token lives in an httpOnly cookie.
 */
export async function api(path: string, init: { method?: string; body?: unknown; token?: string | null } = {}) {
  const headers: Record<string, string> = { "Content-Type": "application/json" };
  if (init.token) headers.Authorization = `Bearer ${init.token}`;
  // Every call says it's the website (shared secret) and whose request it is, so the server's
  // sign-in limits count each visitor separately instead of everyone as the website's one IP.
  if (process.env.RUXIP_SITE_SECRET) {
    headers["X-Ruxip-Site"] = process.env.RUXIP_SITE_SECRET;
    const ip = await visitorIp();
    if (ip) headers["X-Ruxip-Client-IP"] = ip;
  }
  try {
    const res = await fetch(site.apiUrl + path, {
      method: init.method ?? (init.body ? "POST" : "GET"),
      headers,
      body: init.body ? JSON.stringify(init.body) : undefined,
      cache: "no-store",
    });
    const data = await res.json().catch(() => ({}));
    return { ok: res.ok, status: res.status, data };
  } catch {
    return { ok: false, status: 503, data: { error: { message: "Ruxip's server can't be reached right now. Try again in a minute." } } };
  }
}

/** The visitor's address as the host saw it (Vercel puts it first in x-forwarded-for). */
export async function visitorIp(): Promise<string | null> {
  try {
    const h = await requestHeaders();
    const ip = h.get("x-real-ip") ?? h.get("x-forwarded-for")?.split(",")[0];
    return ip?.trim().slice(0, 63) || null;
  } catch {
    return null;   // outside a request (build time)
  }
}

export async function sessionToken() {
  return (await cookies()).get(SESSION_COOKIE)?.value ?? null;
}

export async function getMe(): Promise<Me | null> {
  const token = await sessionToken();
  if (!token) return null;
  const r = await api("/v1/me", { token });
  return r.ok ? (r.data as Me) : null;
}

export function errorText(data: unknown, fallback = "Something went wrong.") {
  const m = (data as { error?: { message?: string } })?.error?.message;
  return typeof m === "string" ? m : fallback;
}
