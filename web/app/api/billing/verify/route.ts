import { NextResponse } from "next/server";
import { api, errorText, sessionToken } from "@/lib/api";

export async function POST(req: Request) {
  const token = await sessionToken();
  if (!token) return NextResponse.json({ error: "Sign in first." }, { status: 401 });
  const b = await req.json().catch(() => ({}));
  const r = await api("/v1/billing/verify", { token, body: { orderId: b.orderId, paymentId: b.paymentId, signature: b.signature } });
  return r.ok ? NextResponse.json(r.data) : NextResponse.json({ error: errorText(r.data) }, { status: r.status });
}
