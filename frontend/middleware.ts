import createMiddleware from 'next-intl/middleware';
import type { NextRequest, NextResponse } from 'next/server';
import { routing } from './i18n/routing';
import { refresh } from './lib/auth/api';
import {
  SESSION_COOKIE,
  decodeSession,
  encodeSession,
  isExpiring,
  sessionCookieOptions,
} from './lib/auth/session';

const intl = createMiddleware(routing);

/**
 * Locale routing, plus the one job only middleware can do: renew the session.
 *
 * A Server Component can read the cookie but cannot write one, so an access
 * token that expires mid-visit could never be replaced from inside a page
 * render. Middleware sees every navigation and owns the response, which makes
 * it the only place the swap can happen without bouncing the trader to sign in
 * again every hour.
 */
export default async function middleware(request: NextRequest) {
  const response = intl(request) as NextResponse;

  const session = decodeSession(request.cookies.get(SESSION_COOKIE)?.value);
  if (!session || !isExpiring(session)) return response;

  const renewed = await refresh(session.refreshToken, session.email).catch(() => null);

  if (renewed) {
    response.cookies.set(SESSION_COOKIE, encodeSession(renewed), sessionCookieOptions);
  } else {
    // The refresh token is spent or revoked. Clearing it here means the next
    // request is cleanly anonymous rather than carrying a token that will 401
    // on every private read.
    response.cookies.set(SESSION_COOKIE, '', { ...sessionCookieOptions, maxAge: 0 });
  }

  return response;
}

export const config = {
  matcher: ['/', '/(mn|en)/:path*', '/((?!api|_next|_vercel|.*\\..*).*)'],
};
