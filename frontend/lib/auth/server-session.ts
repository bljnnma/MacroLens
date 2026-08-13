import { cookies } from 'next/headers';
import {
  SESSION_COOKIE,
  decodeSession,
  encodeSession,
  sessionCookieOptions,
  type Session,
} from './session';

/**
 * Reading and writing the session cookie from the Next server.
 *
 * Server Components may only read — Next allows cookie writes in Server Actions
 * and route handlers, which is why refreshing happens in middleware rather than
 * lazily inside a page render.
 */

export async function getSession(): Promise<Session | null> {
  const store = await cookies();
  return decodeSession(store.get(SESSION_COOKIE)?.value);
}

export async function getAccessToken(): Promise<string | null> {
  return (await getSession())?.accessToken ?? null;
}

export async function isSignedIn(): Promise<boolean> {
  return (await getSession()) !== null;
}

/** Server Actions and route handlers only. */
export async function setSession(session: Session): Promise<void> {
  const store = await cookies();
  store.set(SESSION_COOKIE, encodeSession(session), sessionCookieOptions);
}

export async function clearSession(): Promise<void> {
  const store = await cookies();
  store.set(SESSION_COOKIE, '', { ...sessionCookieOptions, maxAge: 0 });
}
