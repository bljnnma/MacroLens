/**
 * Session shape and cookie policy. Pure — no `next/headers`, no fetch.
 *
 * Middleware imports this, and middleware cannot touch `next/headers`. Anything
 * that reads the actual request lives in `server-session.ts`.
 */

export const SESSION_COOKIE = 'ms_session';

/** Refresh this far before expiry, so a request never races the clock. */
const REFRESH_MARGIN_MS = 60_000;

export interface Session {
  accessToken: string;
  refreshToken: string;
  /**
   * Carried in the cookie so the shell can label the account without an API
   * call on every render. Identity's bearer tokens are opaque, so the address
   * is not recoverable from the token itself.
   */
  email: string;
  /** Epoch milliseconds. */
  expiresAt: number;
}

export interface TokenResponse {
  accessToken: string;
  refreshToken: string;
  expiresIn: number;
}

export function toSession(tokens: TokenResponse, email: string, now = Date.now()): Session {
  return {
    accessToken: tokens.accessToken,
    refreshToken: tokens.refreshToken,
    email,
    expiresAt: now + tokens.expiresIn * 1000,
  };
}

export function isExpiring(session: Session, now = Date.now()): boolean {
  return session.expiresAt - now <= REFRESH_MARGIN_MS;
}

export function decodeSession(raw: string | undefined): Session | null {
  if (!raw) return null;

  try {
    const parsed = JSON.parse(raw) as Partial<Session>;
    if (
      typeof parsed.accessToken !== 'string' ||
      typeof parsed.refreshToken !== 'string' ||
      typeof parsed.email !== 'string' ||
      typeof parsed.expiresAt !== 'number'
    ) {
      return null;
    }
    return parsed as Session;
  } catch {
    // A malformed cookie is treated as no session rather than an error. The only
    // ways to get one are tampering or a format change, and both should land the
    // visitor on the sign-in page, not on a stack trace.
    return null;
  }
}

export function encodeSession(session: Session): string {
  return JSON.stringify(session);
}

/**
 * httpOnly so no script can read the token; SameSite=Lax so it does not ride
 * along on cross-site POSTs.
 */
export const sessionCookieOptions = {
  httpOnly: true,
  sameSite: 'lax',
  secure: process.env.NODE_ENV === 'production',
  path: '/',
  // Bounded by the refresh token's own lifetime on the API side; this is only
  // how long the browser keeps offering it.
  maxAge: 60 * 60 * 24 * 14,
} as const;
