import { getTranslations, setRequestLocale } from 'next-intl/server';
import { redirect } from '@/i18n/routing';
import { AuthForm } from '@/components/auth/auth-form';
import { registerAction } from '@/lib/auth/actions';
import { isSignedIn } from '@/lib/auth/server-session';

export default async function SignUpPage({
  params,
}: {
  params: Promise<{ locale: string }>;
}) {
  const { locale } = await params;
  setRequestLocale(locale);

  if (await isSignedIn()) redirect({ href: '/heatmap', locale });

  const t = await getTranslations('auth');

  return (
    <div className="mx-auto w-full max-w-[380px] pt-8">
      <h1 className="text-[20px] font-semibold text-fg">{t('signUpTitle')}</h1>
      <p className="mt-1.5 mb-8 text-[14px] text-fg-muted">{t('signUpSubtitle')}</p>

      <AuthForm mode="signUp" locale={locale} action={registerAction} />
    </div>
  );
}
