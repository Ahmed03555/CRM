import { cookies } from "next/headers";
import { NextResponse } from "next/server";
import { ACCESS_COOKIE } from "@/lib/api/shared";

/**
 * WebSockets cannot carry an Authorization header, so the SignalR client asks for the
 * short-lived (15 min) access token through this same-origin endpoint right before connecting.
 */
export async function GET() {
  const token = (await cookies()).get(ACCESS_COOKIE)?.value;
  if (!token) return NextResponse.json({ error: "unauthenticated" }, { status: 401 });

  return NextResponse.json({ token }, { headers: { "Cache-Control": "no-store" } });
}
