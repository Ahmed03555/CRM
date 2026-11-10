import "server-only";
import { cookies } from "next/headers";
import { redirect } from "next/navigation";
import { cache } from "react";
import { ACCESS_COOKIE, ApiError, REQUEST_TIMEOUT_MS, parseResponse } from "./shared";
import type { CurrentUser } from "@/lib/types";

const API_URL = process.env.API_URL ?? "http://localhost:5080";

/**
 * Server-side API client used by Server Components (SSR).
 * - Reads the httpOnly access-token cookie (the token never reaches browser JS).
 * - Hard timeout on every request.
 * - Redirects to /login on 401.
 */
export async function apiGet<T>(path: string): Promise<T> {
  const token = (await cookies()).get(ACCESS_COOKIE)?.value;
  if (!token) redirect("/login");

  const response = await fetch(`${API_URL}/api/v1${path}`, {
    headers: { Authorization: `Bearer ${token}`, Accept: "application/json" },
    signal: AbortSignal.timeout(REQUEST_TIMEOUT_MS),
  });

  try {
    return await parseResponse<T>(response);
  } catch (error) {
    if (error instanceof ApiError && error.status === 401) redirect("/login");
    throw error;
  }
}

/**
 * React cache(): the current user is requested by the top bar AND by pages,
 * but the API is called only ONCE per request (request de-duplication).
 */
export const getCurrentUser = cache(() => apiGet<CurrentUser>("/auth/me"));

export { API_URL };
