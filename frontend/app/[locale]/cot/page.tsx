import { getTranslations, setRequestLocale } from 'next-intl/server';
import { fetchCot } from '@/lib/data';
import { formatDateInZone } from '@/lib/format';
import type { Locale } from '@/lib/mock/types';
import { PageHeader } from '@/components/data/section';
import { CotBoard, type CotRow } from '@/components/cot/cot-board';

export default async function CotPage({
  params,
}: {
  params: Promise<{ locale: string }>;
}) {
  const { locale } = await params;
  setRequestLocale(locale);
  const t = await getTranslations('cot');
  const lang = locale as Locale;

  const board = await fetchCot(lang);

  const rows: CotRow[] = board.currencies.map((c) => ({
    ...c,
    reportLabel: t('reportOf', { date: formatDateInZone(c.reportDate, lang) }),
  }));

  return (
    <div className="space-y-8">
      <PageHeader
        title={t('title')}
        subtitle={t('subtitle')}
        action={
          board.reportDate && (
            <span className="rounded-lg border border-line bg-surface px-3 py-2 text-[13px] text-fg-muted">
              {t('reportOf', { date: formatDateInZone(board.reportDate, lang) })}
            </span>
          )
        }
      />

      <CotBoard rows={rows} />

      {/* The one paragraph that keeps the board honest: what this data is,
          what the number means, and why the bars are not comparable. */}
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
