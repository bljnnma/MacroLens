'use client';

import { priceDecimals } from '@/lib/format';
import { useTranslations } from 'next-intl';
import { Line, LineChart, ResponsiveContainer } from 'recharts';
import { Link } from '@/i18n/routing';
import { cn } from '@/lib/utils';
import type { TrendAssetView } from '@/lib/data/types';

const FLAG: Record<string, string> = {
  EURUSD: '🇪🇺', GBPUSD: '🇬🇧', USDJPY: '🇯🇵', AUDUSD: '🇦🇺',
  NZDUSD: '🇳🇿', USDCAD: '🇨🇦', USDCHF: '🇨🇭', NASDAQ: '📈', SPX: '📊', XAUUSD: '🥇', XAGUSD: '🥈',
};

export interface TrendRow extends TrendAssetView {
  asOfLabel: string;
}

export function TrendBoard({ rows }: { rows: TrendRow[] }) {
  return (
    <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 xl:grid-cols-4">
      {rows.map((row) => (
        <TrendCard key={row.symbol} row={row} />
      ))}
    </div>
  );
}

// Shared with the detail page and mirrored by the API label — see priceDecimals.
const digits = priceDecimals;

function TrendCard({ row }: { row: TrendRow }) {
  const t = useTranslations('trend');
  const rising = (row.score ?? 0) > 0;

  return (
    <Link
      href={`/trend/${row.symbol.toLowerCase()}`}
      className="block rounded-[12px] border border-line bg-surface p-4 transition-ui hover:border-line-strong hover:bg-surface-2/50"
    >
      <div className="flex items-center justify-between gap-2">
        <span className="flex items-center gap-2">
          <span className="text-[16px]" aria-hidden>
            {FLAG[row.symbol] ?? '·'}
          </span>
          <span className="font-mono text-[14px] font-semibold text-fg">{row.symbol}</span>
        </span>
        <ScoreBadge n={row.score} />
      </div>

      <div className="mt-3">
        <span data-numeric className="text-[24px] font-semibold tabular-nums text-fg">
          {row.close.toFixed(digits(row.close))}
        </span>
      </div>
      <p className="mt-0.5 text-[11px] text-fg-subtle">
        3d {row.sma3.toFixed(digits(row.close))} · 14d {row.sma14.toFixed(digits(row.close))}
      </p>

      {/* Close vs its 14-day average — the crossover at a glance. */}
      <div className="mt-3 h-14">
        <ResponsiveContainer width="100%" height="100%">
          <LineChart data={row.history} margin={{ top: 2, right: 0, bottom: 0, left: 0 }}>
            <Line
              type="monotone"
              dataKey="sma14"
              stroke="var(--fg-subtle)"
              strokeWidth={1}
              strokeDasharray="3 3"
              dot={false}
              isAnimationActive={false}
            />
            <Line
              type="monotone"
              dataKey="close"
              stroke={rising ? 'var(--pos)' : 'var(--neg)'}
              strokeWidth={1.5}
              dot={false}
              isAnimationActive={false}
            />
          </LineChart>
        </ResponsiveContainer>
      </div>

      <p className="mt-3 truncate text-[11px] text-fg-subtle" title={row.source ?? undefined}>
        {row.asOfLabel}
        {row.source && <> · {row.source.split(' · ')[0]}</>}
      </p>
    </Link>
  );
}

export function ScoreBadge({ n }: { n: number | null }) {
  if (n === null) return <span className="text-[12px] text-fg-subtle">——</span>;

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
