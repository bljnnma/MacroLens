import { getTranslations, setRequestLocale } from 'next-intl/server';
import { fetchTrend } from '@/lib/data';
import { formatDateInZone } from '@/lib/format';
import type { Locale } from '@/lib/mock/types';
import { PageHeader } from '@/components/data/section';
import { TrendBoard, type TrendRow } from '@/components/trend/trend-board';

export default async function TrendPage({
  params,
}: {
  params: Promise<{ locale: string }>;
}) {
  const { locale } = await params;
  setRequestLocale(locale);
  const t = await getTranslations('trend');
  const lang = locale as Locale;

  const board = await fetchTrend(lang);

  const rows: TrendRow[] = board.assets.map((a) => ({
    ...a,
    asOfLabel: t('asOf', { date: formatDateInZone(a.asOf, lang) }),
  }));

  return (
    <div className="space-y-8">
      <PageHeader
        title={t('title')}
        subtitle={t('subtitle')}
        action={
          board.asOf && (
            <span className="rounded-lg border border-line bg-surface px-3 py-2 text-[13px] text-fg-muted">
              {t('asOf', { date: formatDateInZone(board.asOf, lang) })}
            </span>
          )
        }
      />

      <TrendBoard rows={rows} />

      <div className="rounded-[12px] border border-line bg-surface p-5">
        <h2 className="text-[13px] font-semibold uppercase tracking-wider text-fg-subtle">
          {t('aboutTitle')}
        </h2>
        <p className="mt-2 max-w-[720px] text-[13px] leading-relaxed text-fg-muted">
          {t('aboutBody')}
        </p>
      </div>
    </div>
  );
}
