"use client";

import { REQUEST_TIMEOUT_MS, parseResponse } from "./shared";

/**
 * Browser API client. Calls go to the same-origin Next.js proxy route (/api/proxy/...),
 * which attaches the httpOnly token server-side → no token in JavaScript, no CORS preflight.
 * A caller-supplied AbortSignal lets components cancel stale requests (e.g. autocomplete).
 */
async function request<T>(method: string, path: string, body?: unknown, signal?: AbortSignal): Promise<T> {
  const timeout = AbortSignal.timeout(REQUEST_TIMEOUT_MS);
  const response = await fetch(`/api/proxy${path}`, {
    method,
    headers: body === undefined ? undefined : { "Content-Type": "application/json" },
    body: body === undefined ? undefined : JSON.stringify(body),
    signal: signal ? AbortSignal.any([signal, timeout]) : timeout,
  });

  if (response.status === 401) {
    // Outside the React tree (no router here): a full navigation also clears client state.
    window.location.assign("/login");
  }

  return parseResponse<T>(response);
}

export const api = {
  get: <T>(path: string, signal?: AbortSignal) => request<T>("GET", path, undefined, signal),
  post: <T>(path: string, body?: unknown) => request<T>("POST", path, body ?? {}),
  put: <T>(path: string, body: unknown) => request<T>("PUT", path, body),
  patch: <T>(path: string, body: unknown) => request<T>("PATCH", path, body),
  delete: <T>(path: string) => request<T>("DELETE", path),
};
