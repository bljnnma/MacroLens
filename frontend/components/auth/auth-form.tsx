'use client';

import { useActionState } from 'react';
import { useFormStatus } from 'react-dom';
import { useTranslations } from 'next-intl';
import { Link } from '@/i18n/routing';
import type { AuthFormState } from '@/lib/auth/actions';

type Action = (state: AuthFormState, form: FormData) => Promise<AuthFormState>;

export function AuthForm({
  mode,
  locale,
  action,
}: {
  mode: 'signIn' | 'signUp';
  locale: string;
  action: Action;
}) {
  const t = useTranslations('auth');
  const [state, formAction] = useActionState<AuthFormState, FormData>(action, {});

  const isSignIn = mode === 'signIn';

  return (
    <form action={formAction} className="space-y-5">
      <input type="hidden" name="locale" value={locale} />

      {state.error && (
        <p
          role="alert"
          className="rounded-lg border border-neg/30 bg-neg/10 px-3 py-2.5 text-[13px] text-neg"
        >
          {t(errorKey(state.error))}
        </p>
      )}

      <Field
        label={t('email')}
        name="email"
        type="email"
        autoComplete="email"
        required
        autoFocus
      />

      <Field
        label={t('password')}
        name="password"
        type="password"
        // The browser must not offer the previous password when creating a new
        // account, nor treat a new one as a change of an existing login.
        autoComplete={isSignIn ? 'current-password' : 'new-password'}
        required
        minLength={isSignIn ? undefined : 10}
        hint={isSignIn ? undefined : t('passwordHint')}
      />

      <Submit label={isSignIn ? t('signIn') : t('signUp')} pendingLabel={t('submitting')} />

      <p className="text-center text-[13px] text-fg-muted">
        {isSignIn ? t('noAccount') : t('haveAccount')}{' '}
        <Link
          href={isSignIn ? '/signup' : '/signin'}
          className="font-medium text-accent hover:underline"
        >
          {isSignIn ? t('signUp') : t('signIn')}
        </Link>
      </p>
    </form>
  );
}

function errorKey(error: NonNullable<AuthFormState['error']>) {
  switch (error) {
    case 'invalid_credentials':
      return 'errorInvalidCredentials';
    case 'email_taken':
      return 'errorEmailTaken';
    case 'weak_password':
      return 'errorWeakPassword';
    case 'incomplete':
      return 'errorIncomplete';
    default:
      return 'errorUnavailable';
  }
}

function Field({
  label,
  hint,
  ...input
}: React.InputHTMLAttributes<HTMLInputElement> & { label: string; hint?: string }) {
  return (
    <label className="block space-y-1.5">
      <span className="text-[12px] font-medium uppercase tracking-wider text-fg-subtle">
        {label}
      </span>
      <input
        {...input}
        className="w-full rounded-lg border border-line bg-surface px-3 py-2.5 text-[14px] text-fg outline-none transition-ui placeholder:text-fg-subtle focus:border-accent/50 focus:ring-2 focus:ring-accent/20"
      />
      {hint && <span className="block text-[12px] text-fg-subtle">{hint}</span>}
    </label>
  );
}

function Submit({ label, pendingLabel }: { label: string; pendingLabel: string }) {
  const { pending } = useFormStatus();

  return (
    <button
      type="submit"
      disabled={pending}
      className="w-full rounded-lg bg-accent px-4 py-2.5 text-[14px] font-medium text-white transition-ui hover:opacity-90 disabled:opacity-60"
    >
      {pending ? pendingLabel : label}
    </button>
  );
}
