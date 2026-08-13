/**
 * Where the .NET API lives.
 *
 * Its own module because three very different runtimes need it — Server
 * Components, Server Actions and middleware — and the data client cannot be the
 * shared home for it: that file reaches for `next/headers`, which middleware
 * must never import.
 */

export const API_BASE_URL = process.env.API_BASE_URL?.replace(/\/$/, '') ?? '';

/** When unset, the app runs entirely on the local fixture set. */
export const USE_API = API_BASE_URL.length > 0;
