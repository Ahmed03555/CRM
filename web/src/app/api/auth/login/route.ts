import { NextResponse } from "next/server";
import { API_URL } from "@/lib/api/server";
import { REQUEST_TIMEOUT_MS } from "@/lib/api/shared";
import { setAuthCookies, type TokenResponse } from "@/lib/auth-cookies";

/** Exchanges credentials for tokens and stores them in httpOnly cookies. */
export async function POST(request: Request) {
  const body = await request.json();
  const upstream = await fetch(`${API_URL}/api/v1/auth/login`, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(body),
    signal: AbortSignal.timeout(REQUEST_TIMEOUT_MS),
  });

  if (!upstream.ok) {
    return new NextResponse(upstream.body, { status: upstream.status, headers: upstream.headers });
  }

  const tokens = (await upstream.json()) as TokenResponse;
  const response = NextResponse.json({ ok: true });
  setAuthCookies(response, tokens);
  return response;
}
