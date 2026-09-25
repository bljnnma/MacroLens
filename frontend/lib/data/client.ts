/**
 * Server-side fetch wrapper for the .NET API.
 *
 * All calls happen in Server Components, so the base URL can be an internal
 * address and no key or origin is ever exposed to the browser.
 */

import { getAccessToken } from '@/lib/auth/server-session';
import { API_BASE_URL, USE_API } from '@/lib/api-base';

export { API_BASE_URL, USE_API };

export class ApiError extends Error {
  constructor(
    readonly status: number,
    readonly path: string,
    message: string
  ) {
    super(message);
    this.name = 'ApiError';
  }
}

export interface ApiOptions {
  locale: string;
  /** Seconds. Scores change on a scoring run, not continuously. */
  revalidate?: number;
  query?: Record<string, string | number | boolean | undefined>;
}

/**
 * Options for a per-trader read. Deliberately has no `revalidate` field.
 *
 * Next's fetch cache is keyed by URL and shared across every visitor, so a
 * cached `/journal/trades` would hand one trader's history to the next one. The
 * missing field is the safeguard: the private path cannot be told to cache,
 * because there is nothing to tell it with.
 */
export interface PrivateApiOptions {
  locale: string;
  query?: Record<string, string | number | boolean | undefined>;
}

function buildUrl(
  path: string,
  locale: string,
  query?: Record<string, string | number | boolean | undefined>
) {
  const url = new URL(`${API_BASE_URL}${path}`);

  // Locale travels explicitly rather than relying on a forwarded cookie: the
  // server already knows it from the route segment, and the API's resolution
  // order puts ?lang first.
  url.searchParams.set('lang', locale);

  for (const [key, value] of Object.entries(query ?? {})) {
    if (value !== undefined) url.searchParams.set(key, String(value));
  }

  return url;
}

function ensureOk(response: Response, path: string) {
  if (!response.ok) {
    throw new ApiError(
      response.status,
      path,
      `GET ${path} failed with ${response.status} ${response.statusText}`
    );
  }
}

/**
 * Public, shareable data — macro scores, factors, the calendar. Cached, because
 * every visitor is entitled to the same bytes.
 */
export async function apiGet<T>(path: string, options: ApiOptions): Promise<T> {
  const response = await fetch(buildUrl(path, options.locale, options.query), {
    headers: { Accept: 'application/json', 'Accept-Language': options.locale },
    next: { revalidate: options.revalidate ?? 60 },
  });

  ensureOk(response, path);
  return (await response.json()) as T;
}

/**
 * One trader's own data. Never cached, always authenticated.
 *
 * Throws rather than falling back to an anonymous request when no session
 * exists: an unauthenticated call here would either 401 or, worse, succeed
 * against an endpoint that forgot its filter. Failing at the boundary keeps that
 * ambiguity out of the pages.
 */
export async function apiGetPrivate<T>(path: string, options: PrivateApiOptions): Promise<T> {
  const token = await getAccessToken();
  if (!token) {
    throw new ApiError(401, path, `GET ${path} requires a signed-in trader.`);
  }

  const response = await fetch(buildUrl(path, options.locale, options.query), {
    headers: {
      Accept: 'application/json',
      'Accept-Language': options.locale,
      Authorization: `Bearer ${token}`,
    },
    cache: 'no-store',
  });

  ensureOk(response, path);
  return (await response.json()) as T;
}

/**
 * An authenticated write. Same rules as {@link apiGetPrivate}: the token comes
 * from the httpOnly cookie and never reaches the browser, and nothing is cached
 * because a POST has no cacheable meaning.
 *
 * Callable only from Server Actions and route handlers — a Server Component may
 * not perform side effects.
 */
export async function apiPostPrivate<T>(path: string, options: PrivateApiOptions): Promise<T> {
  const token = await getAccessToken();
  if (!token) {
    throw new ApiError(401, path, `POST ${path} requires a signed-in user.`);
  }

  const response = await fetch(buildUrl(path, options.locale, options.query), {
    method: 'POST',
    headers: {
      Accept: 'application/json',
      'Accept-Language': options.locale,
      Authorization: `Bearer ${token}`,
    },
    cache: 'no-store',
  });

  if (!response.ok) {
    throw new ApiError(
      response.status,
      path,
      `POST ${path} failed with ${response.status} ${response.statusText}`
    );
  }

  return (await response.json()) as T;
}
