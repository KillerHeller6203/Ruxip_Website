import { NextResponse } from "next/server";
import { api, errorText } from "@/lib/api";

export async function POST(req: Request) {
  const { email } = await req.json().catch(() => ({}));
  if (typeof email !== "string" || !email.includes("@")) return NextResponse.json({ error: "Enter a valid email address." }, { status: 400 });
  const r = await api("/v1/auth/email/start", { body: { email: email.trim() } });
  return r.ok ? NextResponse.json({ sent: true }) : NextResponse.json({ error: errorText(r.data) }, { status: r.status });
}
