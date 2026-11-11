import { NextResponse } from "next/server";
import { api, errorText, SESSION_COOKIE } from "@/lib/api";

export async function POST(req: Request) {
  const { email, code } = await req.json().catch(() => ({}));
  const r = await api("/v1/auth/email/verify", { body: { email: String(email ?? "").trim(), code: String(code ?? "").trim() } });
  if (!r.ok) return NextResponse.json({ error: errorText(r.data, "That code is not right.") }, { status: r.status });
  const res = NextResponse.json({ ok: true, email: r.data.email });
  res.cookies.set(SESSION_COOKIE, r.data.token, {
    httpOnly: true, secure: process.env.NODE_ENV === "production", sameSite: "lax", path: "/", maxAge: 60 * 60 * 24 * 30,
  });
  return res;
}
