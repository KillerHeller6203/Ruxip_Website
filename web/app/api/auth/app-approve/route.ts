import { NextResponse } from "next/server";
import { api, errorText, sessionToken } from "@/lib/api";

// The desktop app is waiting on a loopback address. The Ruxip server checks that the address
// really is loopback and hands back a one-time code; we only pass the redirect to the browser.
export async function POST(req: Request) {
  const token = await sessionToken();
  if (!token) return NextResponse.json({ error: "Sign in first." }, { status: 401 });
  const { redirect_uri, state } = await req.json().catch(() => ({}));
  const r = await api("/v1/auth/browser/approve", { token, site: true, body: { redirect_uri, state } });
  return r.ok ? NextResponse.json({ redirect: r.data.redirect }) : NextResponse.json({ error: errorText(r.data) }, { status: r.status });
}
