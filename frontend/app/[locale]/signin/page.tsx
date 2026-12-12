import { getTranslations, setRequestLocale } from 'next-intl/server';
import { redirect } from '@/i18n/routing';
import { AuthForm } from '@/components/auth/auth-form';
import { signInAction } from '@/lib/auth/actions';
import { isSignedIn } from '@/lib/auth/server-session';

export default async function SignInPage({
  params,
}: {
  params: Promise<{ locale: string }>;
}) {
  const { locale } = await params;
  setRequestLocale(locale);

  // Already signed in: a second sign-in page would just be a way to lose the
  // session you already have.
  if (await isSignedIn()) redirect({ href: '/heatmap', locale });

  const t = await getTranslations('auth');

  return (
    <div className="mx-auto w-full max-w-[380px] pt-8">
      <h1 className="text-[20px] font-semibold text-fg">{t('signInTitle')}</h1>
      <p className="mt-1.5 mb-8 text-[14px] text-fg-muted">{t('signInSubtitle')}</p>

      <AuthForm mode="signIn" locale={locale} action={signInAction} />
    </div>
  );
}
