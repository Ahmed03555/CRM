import { cookies } from "next/headers";
import { NextResponse } from "next/server";
import { API_URL } from "@/lib/api/server";
import { ACCESS_COOKIE, REFRESH_COOKIE, REQUEST_TIMEOUT_MS } from "@/lib/api/shared";
import { clearAuthCookies } from "@/lib/auth-cookies";

export async function POST() {
  const jar = await cookies();
  const access = jar.get(ACCESS_COOKIE)?.value;
  const refresh = jar.get(REFRESH_COOKIE)?.value;

  if (access && refresh) {
    // Revoke the refresh token server-side; ignore failures (we clear cookies anyway).
    await fetch(`${API_URL}/api/v1/auth/logout`, {
      method: "POST",
      headers: { "Content-Type": "application/json", Authorization: `Bearer ${access}` },
      body: JSON.stringify({ refreshToken: refresh }),
      signal: AbortSignal.timeout(REQUEST_TIMEOUT_MS),
    }).catch(() => undefined);
  }

  const response = NextResponse.json({ ok: true });
  clearAuthCookies(response);
  return response;
}
