import { getTranslations, setRequestLocale } from 'next-intl/server';
import { ArrowLeft } from 'lucide-react';
import { Link } from '@/i18n/routing';
import { fetchTrendDetail } from '@/lib/data';
import { formatDateInZone , priceDecimals } from '@/lib/format';
import type { Locale } from '@/lib/mock/types';
import { cn } from '@/lib/utils';
import { ScoreBadge } from '@/components/trend/trend-board';
import { TrendDetailChart } from '@/components/trend/trend-detail-chart';

const FLAG: Record<string, string> = {
  EURUSD: '🇪🇺', GBPUSD: '🇬🇧', USDJPY: '🇯🇵', AUDUSD: '🇦🇺',
  NZDUSD: '🇳🇿', USDCAD: '🇨🇦', USDCHF: '🇨🇭', NASDAQ: '📈', SPX: '📊', XAUUSD: '🥇', XAGUSD: '🥈',
};

export default async function TrendDetailPage({
  params,
}: {
  params: Promise<{ locale: string; symbol: string }>;
}) {
  const { locale, symbol } = await params;
  setRequestLocale(locale);
  const t = await getTranslations('trend');
  const lang = locale as Locale;

  const detail = await fetchTrendDetail(lang, symbol);

  if (!detail) {
    return (
      <div className="py-24 text-center">
        <h1 className="text-[18px] font-semibold text-fg">{t('notFound')}</h1>
        <Link href="/trend" className="mt-6 inline-block text-[14px] text-accent hover:underline">
          {t('backToBoard')}
        </Link>
      </div>
    );
  }

  const digits = priceDecimals(detail.close);

  return (
    <div className="space-y-8">
      <Link
        href="/trend"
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
            <ScoreBadge n={detail.score} />
          </div>
          <p className="mt-1.5 text-[13px] text-fg-muted">
            {t('asOf', { date: formatDateInZone(detail.asOf, lang) })}
          </p>
          {/* Gold's closes are GLD's, roughly a tenth of spot. Stating the
              series is what stops a reader from concluding the data is broken. */}
          {detail.source && (
            <p className="mt-0.5 font-mono text-[11px] text-fg-subtle">
              {t('sourceLabel')}: {detail.source}
            </p>
          )}
        </div>

        <div className="text-right">
          <div data-numeric className="text-[28px] font-semibold tabular-nums text-fg">
            {detail.close.toFixed(digits)}
          </div>
          {detail.dailyChange !== null && (
            <p
              data-numeric
              className={cn(
                'text-[12px] tabular-nums',
                detail.dailyChange > 0 ? 'text-pos' : detail.dailyChange < 0 ? 'text-neg' : 'text-fg-subtle'
              )}
            >
              {detail.dailyChange >= 0 ? '+' : ''}
              {detail.dailyChange.toFixed(digits)} {t('dayShort')}
            </p>
          )}
        </div>
      </header>

      <section className="grid grid-cols-2 gap-4 sm:grid-cols-3">
        <Stat label={t('sma3')} value={detail.sma3.toFixed(digits)} />
        <Stat label={t('sma14')} value={detail.sma14.toFixed(digits)} />
        <Stat
          label={t('spread')}
          value={`${detail.sma3 >= detail.sma14 ? '+' : ''}${(detail.sma3 - detail.sma14).toFixed(digits)}`}
          tone={detail.sma3 > detail.sma14 ? 'pos' : detail.sma3 < detail.sma14 ? 'neg' : undefined}
        />
      </section>

      <TrendDetailChart history={detail.history} />

      <p className="max-w-[720px] text-[13px] leading-relaxed text-fg-muted">{t('detailHint')}</p>
    </div>
  );
}

function Stat({
  label,
  value,
  tone,
}: {
  label: string;
  value: string;
  tone?: 'pos' | 'neg';
}) {
  return (
    <div className="rounded-[12px] border border-line bg-surface p-4">
      <span className="block text-[11px] font-medium uppercase tracking-wider text-fg-subtle">
        {label}
      </span>
      <span
        data-numeric
        className={cn(
          'mt-1.5 block text-[20px] font-semibold tabular-nums text-fg',
          tone === 'pos' && 'text-pos',
          tone === 'neg' && 'text-neg'
        )}
      >
        {value}
      </span>
    </div>
  );
}
