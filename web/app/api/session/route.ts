import { NextResponse } from "next/server";
import { sessionToken } from "@/lib/api";

// Cheap check for the nav: is there a session cookie? (The account page verifies it properly.)
export async function GET() {
  return NextResponse.json({ signedIn: !!(await sessionToken()) }, { headers: { "Cache-Control": "no-store" } });
}
