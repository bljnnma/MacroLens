import { getLocale, getTranslations } from 'next-intl/server';
import { LogIn, LogOut } from 'lucide-react';
import { Link } from '@/i18n/routing';
import { signOutAction } from '@/lib/auth/actions';
import { getSession } from '@/lib/auth/server-session';

/**
 * Replaces the placeholder name the shell carried through the prototype phase.
 * Reads the session on the server, so an anonymous visitor's markup never
 * contains an account at all.
 */
export async function AccountMenu() {
  const [session, locale, t] = await Promise.all([
    getSession(),
    getLocale(),
    getTranslations('auth'),
  ]);

  if (!session) {
    return (
      <Link
        href="/signin"
        className="flex items-center gap-2 rounded-lg border border-line bg-surface px-2.5 py-1.5 text-[13px] text-fg-muted transition-ui hover:border-line-strong hover:text-fg"
      >
        <LogIn className="size-3.5" aria-hidden />
        <span className="hidden sm:block">{t('signIn')}</span>
      </Link>
    );
  }

  // The address is the label, so the trader can tell which account they are in
  // before writing anything into it.
  const initial = session.email.trim().charAt(0).toUpperCase() || '?';

  return (
    <div className="flex items-center gap-2 rounded-lg border border-line bg-surface py-1 pl-1 pr-1">
      <span className="flex size-6 items-center justify-center rounded-md bg-surface-3 text-[11px] font-semibold text-fg-muted">
        {initial}
      </span>
      <span
        className="hidden max-w-[160px] truncate text-[13px] text-fg-muted sm:block"
        title={session.email}
      >
        {session.email}
      </span>

      <form action={signOutAction}>
        <input type="hidden" name="locale" value={locale} />
        <button
          type="submit"
          aria-label={t('signOut')}
          title={t('signOut')}
          className="flex size-6 items-center justify-center rounded-md text-fg-subtle transition-ui hover:bg-surface-2 hover:text-fg"
        >
          <LogOut className="size-3.5" aria-hidden />
        </button>
      </form>
    </div>
  );
}
