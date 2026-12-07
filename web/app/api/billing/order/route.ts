import { NextResponse } from "next/server";
import { api, errorText, sessionToken } from "@/lib/api";

export async function POST(req: Request) {
  const token = await sessionToken();
  if (!token) return NextResponse.json({ error: "Sign in first." }, { status: 401 });
  const { period, pack } = await req.json().catch(() => ({}));
  // A credit pack or Pro; the server sets the price either way.
  const body = typeof pack === "string" && /^[a-z0-9_-]{1,20}$/.test(pack) ? { pack } : { period: period === "yearly" ? "yearly" : "monthly" };
  const r = await api("/v1/billing/order", { token, body });
  return r.ok ? NextResponse.json(r.data) : NextResponse.json({ error: errorText(r.data) }, { status: r.status });
}
