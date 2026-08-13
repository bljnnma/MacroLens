import { API_BASE_URL, USE_API } from '@/lib/api-base';
import { toSession, type Session, type TokenResponse } from './session';

/**
 * Talks to the API's Identity endpoints from the Next server only.
 *
 * Nothing here runs in the browser, so credentials cross exactly one hop —
 * browser to Next over the page's own origin, then Next to the API — and the
 * API's address stays private, as it already does for every macro read.
 */

export class AuthError extends Error {
  constructor(
    readonly status: number,
    /** A stable key the UI maps to a localized message; never a raw API string. */
    readonly reason: 'invalid_credentials' | 'email_taken' | 'weak_password' | 'unavailable',
    message: string
  ) {
    super(message);
    this.name = 'AuthError';
  }
}

function requireApi() {
  if (!USE_API) {
    throw new AuthError(
      503,
      'unavailable',
      'Sign-in needs the live API. The offline fixture set has no accounts.'
    );
  }
}

async function postJson(path: string, body: unknown): Promise<Response> {
  requireApi();

  return fetch(`${API_BASE_URL}${path}`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json', Accept: 'application/json' },
    body: JSON.stringify(body),
    cache: 'no-store',
  });
}

export async function signIn(email: string, password: string): Promise<Session> {
  const response = await postJson('/api/v1/auth/login', { email, password });

  if (!response.ok) {
    // Identity answers 401 for a wrong password, an unknown address and a
    // locked account alike, and this keeps it that way. Distinguishing them
    // would turn the form into a way to test whether an address has an account.
    throw new AuthError(response.status, 'invalid_credentials', 'Sign-in failed.');
  }

  return toSession((await response.json()) as TokenResponse, email);
}

export async function refresh(refreshToken: string, email: string): Promise<Session | null> {
  const response = await postJson('/api/v1/auth/refresh', { refreshToken });
  if (!response.ok) return null;

  return toSession((await response.json()) as TokenResponse, email);
}

export async function register(email: string, password: string): Promise<void> {
  const response = await postJson('/api/v1/auth/register', { email, password });
  if (response.ok) return;

  // Identity returns a ValidationProblem whose error codes are stable; the
  // human-readable descriptions are not, and can echo the password back.
  const problem = (await response.json().catch(() => null)) as
    | { errors?: Record<string, unknown> }
    | null;
  const codes = Object.keys(problem?.errors ?? {});

  if (codes.some((code) => code.startsWith('DuplicateUserName') || code.startsWith('DuplicateEmail'))) {
    throw new AuthError(response.status, 'email_taken', 'That address already has an account.');
  }
  if (codes.some((code) => code.startsWith('Password'))) {
    throw new AuthError(response.status, 'weak_password', 'Password rejected.');
  }

  throw new AuthError(response.status, 'unavailable', 'Registration failed.');
}
