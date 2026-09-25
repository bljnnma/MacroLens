import { getTranslations, setRequestLocale } from 'next-intl/server';
import { ArrowLeft } from 'lucide-react';
import { Link } from '@/i18n/routing';
import { fetchCotDetail } from '@/lib/data';
import { formatDateInZone } from '@/lib/format';
import type { Locale } from '@/lib/mock/types';
import { cn } from '@/lib/utils';
import { CotDetailView } from '@/components/cot/cot-detail-view';

const FLAG: Record<string, string> = {
  USD: '🇺🇸', EUR: '🇪🇺', GBP: '🇬🇧', JPY: '🇯🇵',
  AUD: '🇦🇺', CHF: '🇨🇭', CAD: '🇨🇦', NZD: '🇳🇿',
  XAUUSD: '🥇', XAGUSD: '🥈', NASDAQ: '📈', SPX: '📊',
};

export default async function CotDetailPage({
  params,
}: {
  params: Promise<{ locale: string; code: string }>;
}) {
  const { locale, code } = await params;
  setRequestLocale(locale);
  const t = await getTranslations('cot');
  const lang = locale as Locale;

  const detail = await fetchCotDetail(lang, code);

  if (!detail) {
    return (
      <div className="py-24 text-center">
        <h1 className="text-[18px] font-semibold text-fg">{t('notFound')}</h1>
        <Link href="/cot" className="mt-6 inline-block text-[14px] text-accent hover:underline">
          {t('backToBoard')}
        </Link>
      </div>
    );
  }

  const positive = detail.net > 0;
  const latestWeek = detail.weeks.at(-1);

  return (
    <div className="space-y-8">
      <Link
        href="/cot"
        className="inline-flex items-center gap-1.5 text-[13px] text-fg-muted transition-ui hover:text-fg"
      >
        <ArrowLeft className="size-3.5" aria-hidden />
        {t('backToBoard')}
      </Link>

      <header className="flex flex-wrap items-start justify-between gap-4">
        <div>
          <div className="flex items-center gap-2.5">
            <span className="text-[22px]" aria-hidden>
              {FLAG[detail.code] ?? '·'}
            </span>
            <h1 className="font-mono text-[24px] font-semibold text-fg">{detail.code}</h1>
            {detail.isExtreme && (
              <span className="rounded-md bg-warn/10 px-2 py-0.5 text-[11px] font-semibold uppercase tracking-wider text-warn ring-1 ring-inset ring-warn/25">
                {t('extreme')}
              </span>
            )}
          </div>
          <p className="mt-1.5 text-[13px] text-fg-muted">
            {t('reportOf', { date: formatDateInZone(detail.reportDate, lang) })}
          </p>
        </div>

        <div className="text-right">
          <div
            data-numeric
            className={cn(
              'text-[28px] font-semibold tabular-nums',
              positive ? 'text-pos' : detail.net < 0 ? 'text-neg' : 'text-fg'
            )}
          >
            {positive ? '+' : ''}
            {detail.net.toFixed(1)}K
          </div>
          <p className="text-[12px] text-fg-subtle">{t('netHint')}</p>
          {/* The split the net hides: −12.4K reads very differently against a
              thin book than against a crowded two-sided one. */}
          {latestWeek && latestWeek.longShare !== null && latestWeek.shortShare !== null && (
            <p data-numeric className="mt-1 font-mono text-[12px] text-fg-muted">
              {t('splitLabel', {
                long: latestWeek.longShare.toFixed(2),
                short: latestWeek.shortShare.toFixed(2),
              })}
            </p>
          )}
        </div>
      </header>

      <section className="grid grid-cols-2 gap-4 sm:grid-cols-4">
        <Stat
          label={t('weeklyChangeLabel')}
          value={
            detail.weeklyChange === null
              ? '——'
              : `${detail.weeklyChange >= 0 ? '+' : ''}${detail.weeklyChange.toFixed(1)}K`
          }
          tone={detail.weeklyChange === null ? undefined : detail.weeklyChange >= 0 ? 'pos' : 'neg'}
        />
        <Stat label={t('percentile')} value={detail.percentile.toFixed(0)} />
        <Stat
          label={t('windowHigh')}
          value={`+${detail.windowHigh.net.toFixed(1)}K`}
          detail={formatDateInZone(detail.windowHigh.period, lang)}
        />
        <Stat
          label={t('windowLow')}
          value={`${detail.windowLow.net.toFixed(1)}K`}
          detail={formatDateInZone(detail.windowLow.period, lang)}
        />
      </section>

      <CotDetailView history={detail.history} weeks={detail.weeks} />

      <p className="max-w-[720px] text-[13px] leading-relaxed text-fg-muted">{t('detailHint')}</p>
    </div>
  );
}

function Stat({
  label,
  value,
  detail,
  tone,
}: {
  label: string;
  value: string;
  detail?: string;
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
      {detail && <span className="mt-0.5 block text-[11px] text-fg-subtle">{detail}</span>}
    </div>
  );
}
