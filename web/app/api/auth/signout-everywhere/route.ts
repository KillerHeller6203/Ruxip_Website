import { NextResponse } from "next/server";
import { api, errorText, sessionToken, SESSION_COOKIE } from "@/lib/api";

// Every PC and browser signed in to this account has to sign in again (a lost laptop, a shared
// password). The server stops accepting every token issued until now; this browser's cookie goes too.
export async function POST() {
  const token = await sessionToken();
  if (!token) return NextResponse.json({ error: "Sign in first." }, { status: 401 });
  const r = await api("/v1/auth/signout-everywhere", { token, method: "POST" });
  if (!r.ok) return NextResponse.json({ error: errorText(r.data) }, { status: r.status });
  const res = NextResponse.json({ signedOut: true });
  res.cookies.delete(SESSION_COOKIE);
  return res;
}
