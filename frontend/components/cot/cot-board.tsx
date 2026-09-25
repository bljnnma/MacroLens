'use client';

import { useTranslations } from 'next-intl';
import { Area, AreaChart, ReferenceLine, ResponsiveContainer } from 'recharts';
import { Link } from '@/i18n/routing';
import { cn } from '@/lib/utils';
import type { CotCurrencyView } from '@/lib/data/types';

const FLAG: Record<string, string> = {
  USD: '🇺🇸', EUR: '🇪🇺', GBP: '🇬🇧', JPY: '🇯🇵',
  AUD: '🇦🇺', CHF: '🇨🇭', CAD: '🇨🇦', NZD: '🇳🇿',
  // Asset-level contracts: the board mixes currencies and instruments on
  // purpose, exactly as the CFTC report itself does.
  XAUUSD: '🥇', XAGUSD: '🥈', NASDAQ: '📈', SPX: '📊',
};

export interface CotRow extends CotCurrencyView {
  reportLabel: string;
}

/**
 * One card per currency, ranked by percentile.
 *
 * Deliberately NOT a shared bar chart across currencies: net contract counts
 * live on per-market scales (EUR open interest dwarfs NZD's), so a common axis
 * would rank market size and call it positioning. Percentile is the only
 * cross-currency number on the board, and it is what orders it.
 */
export function CotBoard({ rows }: { rows: CotRow[] }) {
  return (
    <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 xl:grid-cols-4">
      {rows.map((row) => (
        <CotCard key={row.currency} row={row} />
      ))}
    </div>
  );
}

function CotCard({ row }: { row: CotRow }) {
  const t = useTranslations('cot');
  const positive = row.net > 0;

  return (
    // The whole card is the link — a separate "details" affordance would just
    // be a smaller click target for the same destination.
    <Link
      href={`/cot/${row.currency.toLowerCase()}`}
      className="block rounded-[12px] border border-line bg-surface p-4 transition-ui hover:border-line-strong hover:bg-surface-2/50"
    >
      <div className="flex items-center justify-between gap-2">
        <span className="flex items-center gap-2">
          <span className="text-[16px]" aria-hidden>
            {FLAG[row.currency] ?? '·'}
          </span>
          <span className="font-mono text-[14px] font-semibold text-fg">{row.currency}</span>
        </span>

        <span className="flex items-center gap-1.5">
          {row.isExtreme && (
            <span className="rounded-md bg-warn/10 px-1.5 py-0.5 text-[10px] font-semibold uppercase tracking-wider text-warn ring-1 ring-inset ring-warn/25">
              {t('extreme')}
            </span>
          )}
          <NormalizedBadge n={row.normalized} />
        </span>
      </div>

      <div className="mt-3 flex items-baseline gap-2">
        <span
          data-numeric
          className={cn(
            'text-[24px] font-semibold tabular-nums',
            positive ? 'text-pos' : row.net < 0 ? 'text-neg' : 'text-fg'
          )}
        >
          {positive ? '+' : ''}
          {row.net.toFixed(1)}K
        </span>
        {row.weeklyChange !== null && (
          <span data-numeric className="text-[12px] tabular-nums text-fg-muted">
            {row.weeklyChange >= 0 ? '+' : ''}
            {row.weeklyChange.toFixed(1)}K {t('weekShort')}
          </span>
        )}
      </div>
      <p className="mt-0.5 text-[11px] text-fg-subtle">{t('netHint')}</p>

      <div className="mt-3 h-14">
        <Sparkline history={row.history} positive={positive} />
      </div>

      <div className="mt-3">
        <div className="flex items-center justify-between text-[11px] text-fg-subtle">
          <span>{t('percentile')}</span>
          <span data-numeric className="tabular-nums">
            {row.percentile.toFixed(0)}
          </span>
        </div>
        <div className="relative mt-1 h-1.5 rounded-full bg-surface-3">
          <div
            className={cn(
              'absolute inset-y-0 left-0 rounded-full',
              row.isExtreme ? 'bg-warn' : 'bg-accent'
            )}
            style={{ width: `${Math.max(2, Math.min(100, row.percentile))}%` }}
          />
        </div>
      </div>

      <p className="mt-3 text-[11px] text-fg-subtle">{row.reportLabel}</p>
    </Link>
  );
}

function Sparkline({
  history,
  positive,
}: {
  history: CotCurrencyView['history'];
  positive: boolean;
}) {
  const stroke = positive ? 'var(--pos)' : 'var(--neg)';

  return (
    <ResponsiveContainer width="100%" height="100%">
      <AreaChart data={history} margin={{ top: 2, right: 0, bottom: 0, left: 0 }}>
        <defs>
          <linearGradient id={`cot-${positive ? 'pos' : 'neg'}`} x1="0" y1="0" x2="0" y2="1">
            <stop offset="0%" stopColor={stroke} stopOpacity={0.25} />
            <stop offset="100%" stopColor={stroke} stopOpacity={0} />
          </linearGradient>
        </defs>
        {/* The zero line is the story: which side of flat the specs sit on. */}
        <ReferenceLine y={0} stroke="var(--line-strong)" strokeDasharray="3 3" />
        <Area
          type="monotone"
          dataKey="net"
          stroke={stroke}
          strokeWidth={1.5}
          fill={`url(#cot-${positive ? 'pos' : 'neg'})`}
          isAnimationActive={false}
          dot={false}
        />
      </AreaChart>
    </ResponsiveContainer>
  );
}

function NormalizedBadge({ n }: { n: number | null }) {
  if (n === null) {
    return <span className="text-[12px] text-fg-subtle">——</span>;
  }

  return (
    <span
      data-numeric
      className={cn(
        'inline-flex min-w-8 items-center justify-center rounded-md px-1.5 py-0.5 text-[12px] font-semibold tabular-nums ring-1 ring-inset',
        n >= 2 && 'bg-pos/15 text-pos ring-pos/30',
        n === 1 && 'bg-pos/10 text-pos ring-pos/20',
        n === 0 && 'bg-surface-2 text-fg-muted ring-line',
        n === -1 && 'bg-neg/10 text-neg ring-neg/20',
        n <= -2 && 'bg-neg/15 text-neg ring-neg/30'
      )}
    >
      {n > 0 ? `+${n}` : n}
    </span>
  );
}
