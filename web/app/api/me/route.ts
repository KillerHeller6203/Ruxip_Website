import { NextResponse } from "next/server";
import { api, errorText, sessionToken, SESSION_COOKIE } from "@/lib/api";

export async function DELETE() {
  const token = await sessionToken();
  if (!token) return NextResponse.json({ error: "Sign in first." }, { status: 401 });
  const r = await api("/v1/me", { token, method: "DELETE" });
  if (!r.ok) return NextResponse.json({ error: errorText(r.data) }, { status: r.status });
  const res = NextResponse.json({ deleted: true });
  res.cookies.delete(SESSION_COOKIE);
  return res;
}
