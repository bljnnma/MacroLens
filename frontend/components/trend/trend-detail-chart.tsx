'use client';

import { useMemo, useState } from 'react';
import { useLocale, useTranslations } from 'next-intl';
import {
  CartesianGrid,
  Line,
  LineChart,
  ResponsiveContainer,
  Tooltip,
  XAxis,
  YAxis,
} from 'recharts';
import { cn } from '@/lib/utils';
import { formatAxisDate, priceDecimals } from '@/lib/format';
import type { TrendPointView } from '@/lib/data/types';
import type { Locale } from '@/lib/mock/types';

type Range = '1m' | '3m' | '1y';

const DAYS: Record<Range, number> = { '1m': 22, '3m': 66, '1y': 261 };

/**
 * Price with both moving averages — the diagram version of the heatmap cell.
 * The SMA series arrive computed from the API, so the crossover drawn here is
 * the exact crossover the score came from; the chart never recomputes it.
 */
export function TrendDetailChart({ history }: { history: TrendPointView[] }) {
  const t = useTranslations('trend');
  const locale = useLocale();
  const [range, setRange] = useState<Range>('3m');

  const visible = useMemo(() => history.slice(-DAYS[range]), [history, range]);

  // Shared with the board, the detail header and the API label. The axis had
  // its own two-band rule and printed silver as "49.0000".
  const precision = priceDecimals(history.at(-1)?.close ?? 1);

  const formatDate = (iso: string) =>
    formatAxisDate(iso, locale as Locale, range === '1y' ? 'month' : 'day');

  return (
    <div className="rounded-[12px] border border-line bg-surface p-5">
      <div className="mb-4 flex flex-wrap items-center justify-between gap-3">
        <h2 className="text-[13px] font-semibold uppercase tracking-wider text-fg-subtle">
          {t('chartTitle')}
        </h2>
        <div className="flex items-center gap-4">
          <Legend />
          <div className="flex gap-1">
            {(Object.keys(DAYS) as Range[]).map((option) => (
              <button
                key={option}
                type="button"
                onClick={() => setRange(option)}
                className={cn(
                  'rounded-lg px-2.5 py-1 text-[12px] font-medium transition-ui',
                  range === option
                    ? 'bg-accent/15 text-accent ring-1 ring-inset ring-accent/30'
                    : 'text-fg-muted hover:bg-surface-2 hover:text-fg'
                )}
              >
                {t(`range.${option}`)}
              </button>
            ))}
          </div>
        </div>
      </div>

      <div className="h-[340px]">
        <ResponsiveContainer width="100%" height="100%">
          <LineChart data={visible} margin={{ top: 8, right: 8, bottom: 0, left: 0 }}>
            <CartesianGrid stroke="var(--line)" strokeDasharray="3 3" vertical={false} />
            <XAxis
              dataKey="date"
              tickFormatter={formatDate}
              tick={{ fill: 'var(--fg-subtle)', fontSize: 11 }}
              tickLine={false}
              axisLine={{ stroke: 'var(--line)' }}
              minTickGap={48}
            />
            <YAxis
              domain={['auto', 'auto']}
              tickFormatter={(v: number) => v.toFixed(precision)}
              tick={{ fill: 'var(--fg-subtle)', fontSize: 11 }}
              tickLine={false}
              axisLine={false}
              width={64}
            />
            <Tooltip
              cursor={{ stroke: 'var(--line-strong)' }}
              contentStyle={{
                background: 'var(--surface)',
                border: '1px solid var(--line)',
                borderRadius: 8,
                fontSize: 12,
                color: 'var(--fg)',
              }}
              labelFormatter={(iso) => formatDate(String(iso))}
              formatter={(value, name) => [
                Number(value).toFixed(precision),
                name === 'close' ? t('close') : name === 'sma3' ? t('sma3') : t('sma14'),
              ]}
            />
            <Line
              type="monotone"
              dataKey="close"
              stroke="var(--fg)"
              strokeWidth={1.25}
              strokeOpacity={0.55}
              dot={false}
              isAnimationActive={false}
            />
            <Line
              type="monotone"
              dataKey="sma3"
              stroke="var(--accent)"
              strokeWidth={1.75}
              dot={false}
              isAnimationActive={false}
            />
            <Line
              type="monotone"
              dataKey="sma14"
              stroke="var(--warn)"
              strokeWidth={1.75}
              dot={false}
              isAnimationActive={false}
            />
          </LineChart>
        </ResponsiveContainer>
      </div>
    </div>
  );
}

function Legend() {
  const t = useTranslations('trend');

  return (
    <span className="flex items-center gap-3 text-[11px] text-fg-muted">
      <LegendItem colorVar="--fg" label={t('close')} muted />
      <LegendItem colorVar="--accent" label={t('sma3')} />
      <LegendItem colorVar="--warn" label={t('sma14')} />
    </span>
  );
}

function LegendItem({
  colorVar,
  label,
  muted,
}: {
  colorVar: string;
  label: string;
  muted?: boolean;
}) {
  return (
    <span className="flex items-center gap-1.5">
      <span
        className="h-0.5 w-4 rounded-full"
        style={{ background: `var(${colorVar})`, opacity: muted ? 0.55 : 1 }}
        aria-hidden
      />
      {label}
    </span>
  );
}
