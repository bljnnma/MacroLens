import { getTranslations, setRequestLocale } from 'next-intl/server';
import { fetchMeta } from '@/lib/data';
import { apiMe, apiSyncStatus } from '@/lib/data/admin';
import { USE_API } from '@/lib/data/client';
import { formatDateInZone, formatTimeInZone } from '@/lib/format';
import type { Locale } from '@/lib/mock/types';
import { PageHeader } from '@/components/data/section';
import { SettingsPanel } from '@/components/settings/settings-panel';
import { AdminPanel } from '@/components/settings/admin-panel';

/**
 * Live scheduler state must never be served from a shared cache, and the admin
 * reads below enforce that themselves. Declared here as well so the PAGE is not
 * cached around them.
 */
export const dynamic = 'force-dynamic';

export default async function SettingsPage({ params }: { params: Promise<{ locale: string }> }) {
  const { locale } = await params;
  setRequestLocale(locale);
  const t = await getTranslations();
  const lang = locale as Locale;

  const meta = await fetchMeta(lang);
  const calculatedAt = meta.lastCalculation;

  // Guests and ordinary traders simply do not see the section. The endpoints
  // enforce the policy regardless — this only decides whether to OFFER an
  // action, which is a courtesy rather than a control.
  //
  // Offline demo mode has no API to ask, so nobody is an admin there.
  const user = USE_API ? await apiMe(lang) : null;
  const status = user?.isAdmin ? await apiSyncStatus(lang) : null;

  return (
    <div className="space-y-8">
      <PageHeader title={t('settings.title')} subtitle={t('settings.subtitle')} />
      <SettingsPanel
        sampleIso={meta.dataAsOf ?? new Date().toISOString()}
        engineVersion={meta.engineVersion}
        profiles={meta.activeProfiles}
        lastCalculation={
          calculatedAt
            ? `${formatDateInZone(calculatedAt, lang)} ${formatTimeInZone(calculatedAt, lang)}`
            : '—'
        }
        dataSource={meta.dataSource}
      />

      {user?.isAdmin && status && (
        <div className="max-w-[980px]">
          <AdminPanel user={user} status={status} locale={lang} />
        </div>
      )}
    </div>
  );
}
