'use server';

import { redirect } from '@/i18n/routing';
import { AuthError, register, signIn } from './api';
import { clearSession, setSession } from './server-session';

/**
 * Server Actions rather than route handlers: Next verifies the request's origin
 * on an action, so the sign-in POST is not forgeable from another site. A route
 * handler would need that check written by hand.
 */

export interface AuthFormState {
  /** A message key, resolved to mn/en by the form. Never a raw API string. */
  error?: 'invalid_credentials' | 'email_taken' | 'weak_password' | 'unavailable' | 'incomplete';
}

function read(form: FormData, field: string): string {
  const value = form.get(field);
  return typeof value === 'string' ? value.trim() : '';
}

export async function signInAction(
  _previous: AuthFormState,
  form: FormData
): Promise<AuthFormState> {
  const locale = read(form, 'locale') || 'mn';
  const email = read(form, 'email');
  // Not trimmed: leading and trailing spaces are legitimate password characters.
  const password = (form.get('password') as string | null) ?? '';

  if (!email || !password) return { error: 'incomplete' };

  try {
    await setSession(await signIn(email, password));
  } catch (error) {
    return { error: error instanceof AuthError ? error.reason : 'unavailable' };
  }

  // redirect throws, so nothing below runs. next-intl types it as void rather
  // than never, which is the only reason the unreachable return exists.
  redirect({ href: '/heatmap', locale });
  return {};
}

export async function registerAction(
  _previous: AuthFormState,
  form: FormData
): Promise<AuthFormState> {
  const locale = read(form, 'locale') || 'mn';
  const email = read(form, 'email');
  const password = (form.get('password') as string | null) ?? '';

  if (!email || !password) return { error: 'incomplete' };

  try {
    await register(email, password);
    // Straight in. Email confirmation is off until a mail provider exists, so
    // asking the trader to check an inbox nothing will arrive in would strand them.
    await setSession(await signIn(email, password));
  } catch (error) {
    return { error: error instanceof AuthError ? error.reason : 'unavailable' };
  }

  redirect({ href: '/heatmap', locale });
  return {};
}

export async function signOutAction(formData: FormData): Promise<void> {
  const locale = read(formData, 'locale') || 'mn';
  await clearSession();
  redirect({ href: '/heatmap', locale });
}
