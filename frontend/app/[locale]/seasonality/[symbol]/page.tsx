import { getTranslations, setRequestLocale } from 'next-intl/server';
import { ArrowLeft } from 'lucide-react';
import { Link } from '@/i18n/routing';
import { fetchSeasonalityDetail } from '@/lib/data';
import { isReliable } from '@/lib/seasonality/rules';
import {
  SeasonalityChart,
  SeasonalityTable,
  type SeasonalRow,
} from '@/components/seasonality/seasonality-chart';

const FLAG: Record<string, string> = {
  EURUSD: '🇪🇺', GBPUSD: '🇬🇧', USDJPY: '🇯🇵', AUDUSD: '🇦🇺',
  NZDUSD: '🇳🇿', USDCAD: '🇨🇦', USDCHF: '🇨🇭', NASDAQ: '📈', SPX: '📊',
  XAUUSD: '🥇', XAGUSD: '🥈', DXY: '💵',
};

const MONTH_KEYS = [
  'jan', 'feb', 'mar', 'apr', 'may', 'jun',
  'jul', 'aug', 'sep', 'oct', 'nov', 'dec',
] as const;

export default async function SeasonalityDetailPage({
  params,
}: {
  params: Promise<{ locale: string; symbol: string }>;
}) {
  const { locale, symbol } = await params;
  setRequestLocale(locale);
  const t = await getTranslations('seasonality');

  const detail = await fetchSeasonalityDetail(locale as never, symbol);

  if (!detail) {
    return (
      <div className="py-24 text-center">
        <h1 className="text-[18px] font-semibold text-fg">{t('notFound')}</h1>
        <Link
          href="/seasonality"
          className="mt-6 inline-block text-[14px] text-accent hover:underline"
        >
          {t('backToBoard')}
        </Link>
      </div>
    );
  }

  const rows: SeasonalRow[] = detail.months.map((m) => ({
    ...m,
    label: t(`months.${MONTH_KEYS[m.month - 1]}`),
    reliable: isReliable(m),
  }));

  const reliableCount = rows.filter((r) => r.reliable).length;

  return (
    <div className="space-y-8">
      <Link
        href="/seasonality"
        className="inline-flex items-center gap-1.5 text-[13px] text-fg-muted transition-ui hover:text-fg"
      >
        <ArrowLeft className="size-3.5" aria-hidden />
        {t('backToBoard')}
      </Link>

      <header className="flex flex-wrap items-start justify-between gap-4">
        <div>
          <div className="flex items-center gap-2.5">
            <span className="text-[22px]" aria-hidden>
              {FLAG[detail.symbol] ?? '·'}
            </span>
            <h1 className="font-mono text-[24px] font-semibold text-fg">{detail.symbol}</h1>
          </div>
          <p className="mt-1.5 text-[13px] text-fg-muted">
            {t('since', { year: detail.firstYear, count: detail.sampleMonths })}
          </p>
          {detail.source && (
            <p className="mt-0.5 font-mono text-[11px] text-fg-subtle">
              {t('sourceLabel')}: {detail.source}
            </p>
          )}
        </div>

        <div className="text-right">
          <div data-numeric className="text-[28px] font-semibold tabular-nums text-fg">
            {reliableCount}
            <span className="text-[16px] font-normal text-fg-muted"> / 12</span>
          </div>
          <p className="text-[12px] text-fg-subtle">{t('reliableMonths')}</p>
        </div>
      </header>

      <SeasonalityChart rows={rows} />
      <SeasonalityTable rows={rows} />

      <p className="max-w-[720px] text-[13px] leading-relaxed text-fg-muted">{t('detailHint')}</p>
    </div>
  );
}
