import "server-only";
import { cookies } from "next/headers";
import { site } from "./site";

export const SESSION_COOKIE = "rx_session";

export type Me = {
  email: string;
  createdAt: string;
  plan: "free" | "pro";
  planUntil: string | null;
  usedToday: number;
  dailyLimit: number;
  payments: { date: string; amount: number; period: string; id: string }[];
};

/**
 * Calls the Ruxip server from the website's own server. The browser never sees the
 * server's address or the session token: the token lives in an httpOnly cookie.
 */
export async function api(path: string, init: { method?: string; body?: unknown; token?: string | null; site?: boolean } = {}) {
  const headers: Record<string, string> = { "Content-Type": "application/json" };
  if (init.token) headers.Authorization = `Bearer ${init.token}`;
  if (init.site && process.env.RUXIP_SITE_SECRET) headers["X-Ruxip-Site"] = process.env.RUXIP_SITE_SECRET;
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
