import type { ProblemDetails } from "@/lib/types";

/** Every external call has a hard timeout so a slow backend can never hang a render. */
export const REQUEST_TIMEOUT_MS = 10_000;

export const ACCESS_COOKIE = "crm_at";
export const REFRESH_COOKIE = "crm_rt";

export class ApiError extends Error {
  constructor(
    public readonly status: number,
    public readonly problem: ProblemDetails | null,
  ) {
    super(problem?.detail ?? problem?.title ?? `Request failed with status ${status}`);
  }
}

/** Shared response handling for the server and the browser client (one implementation). */
export async function parseResponse<T>(response: Response): Promise<T> {
  if (response.status === 204) return undefined as T;

  const isJson = response.headers.get("content-type")?.includes("json");
  const body = isJson ? await response.json() : null;

  if (!response.ok) throw new ApiError(response.status, body as ProblemDetails | null);
  return body as T;
}

/** Builds "?a=1&b=2" skipping empty values, so callers never hand-concatenate URLs. */
export function toQuery(params: Record<string, string | number | boolean | undefined | null>): string {
  const search = new URLSearchParams();
  for (const [key, value] of Object.entries(params)) {
    if (value !== undefined && value !== null && value !== "") search.set(key, String(value));
  }
  const qs = search.toString();
  return qs ? `?${qs}` : "";
}
