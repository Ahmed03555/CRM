import { NextResponse, type NextRequest } from "next/server";
import { ACCESS_COOKIE, REFRESH_COOKIE, REQUEST_TIMEOUT_MS } from "@/lib/api/shared";
import { setAuthCookies, type TokenResponse } from "@/lib/auth-cookies";

const API_URL = process.env.API_URL ?? "http://localhost:5080";

/**
 * Optimistic auth gate (runs before rendering):
 *  - no tokens at all        → redirect to /login
 *  - access token expired    → silently rotate it with the refresh token, then continue
 * Real authorization is still enforced by the API on every call.
 */
export async function proxy(request: NextRequest) {
  const access = request.cookies.get(ACCESS_COOKIE)?.value;
  const refresh = request.cookies.get(REFRESH_COOKIE)?.value;

  if (access) return NextResponse.next();
  if (!refresh) return redirectToLogin(request);

  try {
    const upstream = await fetch(`${API_URL}/api/v1/auth/refresh`, {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ refreshToken: refresh }),
      signal: AbortSignal.timeout(REQUEST_TIMEOUT_MS),
    });
    if (!upstream.ok) return redirectToLogin(request);

    const tokens = (await upstream.json()) as TokenResponse;
    // Make the new token visible to THIS request's server components and the browser.
    request.cookies.set(ACCESS_COOKIE, tokens.accessToken);
    const response = NextResponse.next({ request: { headers: request.headers } });
    setAuthCookies(response, tokens);
    return response;
  } catch {
    return redirectToLogin(request);
  }
}

function redirectToLogin(request: NextRequest) {
  if (request.nextUrl.pathname.startsWith("/api/")) {
    return NextResponse.json({ title: "Unauthorized" }, { status: 401 });
  }
  const url = new URL("/login", request.url);
  url.searchParams.set("next", request.nextUrl.pathname);
  return NextResponse.redirect(url);
}

export const config = {
  // Everything except the login page, auth endpoints and static files.
  matcher: ["/((?!login|api/auth|_next/static|_next/image|favicon.ico|robots.txt).*)"],
};
