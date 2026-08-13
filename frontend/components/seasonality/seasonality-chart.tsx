'use client';

import { useTranslations } from 'next-intl';
import {
  Bar,
  CartesianGrid,
  Cell,
  ComposedChart,
  Line,
  ReferenceLine,
  ResponsiveContainer,
  Scatter,
  Tooltip,
  XAxis,
  YAxis,
} from 'recharts';
import { cn } from '@/lib/utils';
import type { SeasonalMonthView } from '@/lib/data/types';

export interface SeasonalRow extends SeasonalMonthView {
  label: string;
  reliable: boolean;
}

/**
 * Full-history average as bars, the ten-year average as a marker on top, and
 * this year as a line.
 *
 * The ten-year figure is an overlay rather than the bar precisely because it is
 * the less trustworthy number: where the marker sits far from its bar, the
 * "pattern" is an artefact of where the count started. Charting it alone —
 * which is the industry habit — hides exactly that.
 */
export function SeasonalityChart({ rows }: { rows: SeasonalRow[] }) {
  const t = useTranslations('seasonality');

  return (
    <div className="rounded-[12px] border border-line bg-surface p-5">
      <div className="mb-4 flex flex-wrap items-center justify-between gap-3">
        <h2 className="text-[13px] font-semibold uppercase tracking-wider text-fg-subtle">
          {t('chartTitle')}
        </h2>
        <span className="flex flex-wrap items-center gap-3 text-[11px] text-fg-muted">
          <span className="flex items-center gap-1.5">
            <span className="h-2.5 w-3 rounded-[2px] bg-accent" aria-hidden />
            {t('allYears')}
          </span>
          <span className="flex items-center gap-1.5">
            <span className="size-2 rotate-45 border border-fg" aria-hidden />
            {t('tenYears')}
          </span>
          <span className="flex items-center gap-1.5">
            <span className="h-0.5 w-4 rounded-full bg-warn" aria-hidden />
            {t('thisYear')}
          </span>
        </span>
      </div>

      <div className="h-[340px]">
        <ResponsiveContainer width="100%" height="100%">
          <ComposedChart data={rows} margin={{ top: 8, right: 8, bottom: 0, left: 0 }}>
            <CartesianGrid stroke="var(--line)" strokeDasharray="3 3" vertical={false} />
            <XAxis
              dataKey="label"
              tick={{ fill: 'var(--fg-subtle)', fontSize: 11 }}
              tickLine={false}
              axisLine={{ stroke: 'var(--line)' }}
            />
            <YAxis
              tickFormatter={(v: number) => `${v}%`}
              tick={{ fill: 'var(--fg-subtle)', fontSize: 11 }}
              tickLine={false}
              axisLine={false}
              width={52}
            />
            <Tooltip
              cursor={{ fill: 'var(--surface-2)' }}
              contentStyle={{
                background: 'var(--surface)',
                border: '1px solid var(--line)',
                borderRadius: 8,
                fontSize: 12,
                color: 'var(--fg)',
              }}
              formatter={(value, name) => [
                `${Number(value).toFixed(2)}%`,
                name === 'allAverage'
                  ? t('allYears')
                  : name === 'recentAverage'
                    ? t('tenYears')
                    : t('thisYear'),
              ]}
            />
            <ReferenceLine y={0} stroke="var(--line-strong)" />
            <Bar dataKey="allAverage" radius={[3, 3, 0, 0]} isAnimationActive={false}>
              {rows.map((row) => (
                <Cell
                  key={row.month}
                  // Muted unless the direction actually held across the years.
                  // A confident colour on a coin-flip month would undo the point
                  // of measuring the hit rate at all.
                  fill={row.reliable ? 'var(--accent)' : 'var(--surface-3)'}
                />
              ))}
            </Bar>
            <Scatter dataKey="recentAverage" fill="var(--fg)" shape="diamond" isAnimationActive={false} />
            <Line
              type="monotone"
              dataKey="thisYear"
              stroke="var(--warn)"
              strokeWidth={1.75}
              strokeDasharray="4 3"
              dot={{ r: 2.5, fill: 'var(--warn)' }}
              connectNulls
              isAnimationActive={false}
            />
          </ComposedChart>
        </ResponsiveContainer>
      </div>
    </div>
  );
}

/** The numbers the chart cannot show: sample sizes and dispersion, per month. */
export function SeasonalityTable({ rows }: { rows: SeasonalRow[] }) {
  const t = useTranslations('seasonality');

  return (
    <div className="overflow-hidden rounded-[12px] border border-line bg-surface">
      <div className="overflow-x-auto">
        <table className="w-full border-collapse text-left">
          <thead>
            <tr className="border-b border-line">
              <Th className="pl-4">{t('month')}</Th>
              <Th className="text-right">{t('allAvg')}</Th>
              <Th className="text-right">{t('allHit')}</Th>
              <Th className="text-right">{t('recentAvg')}</Th>
              <Th className="text-right">{t('recentHit')}</Th>
              <Th className="hidden text-right sm:table-cell">{t('stdDev')}</Th>
              <Th className="pr-4 text-right">{t('thisYear')}</Th>
            </tr>
          </thead>
          <tbody>
            {rows.map((row) => (
              <tr key={row.month} className="border-b border-line last:border-0">
                <Td className="pl-4">
                  <span className="flex items-center gap-2">
                    <span className="text-[13px] text-fg">{row.label}</span>
                    {row.reliable && (
                      <span className="rounded-md bg-accent/10 px-1.5 py-0.5 text-[10px] font-semibold uppercase tracking-wider text-accent ring-1 ring-inset ring-accent/25">
                        {t('reliable')}
                      </span>
                    )}
                  </span>
                </Td>
                <Num value={row.allAverage} />
                <Td className="text-right">
                  <Hit positive={row.allPositive} count={row.allCount} />
                </Td>
                <Num value={row.recentAverage} />
                <Td className="text-right">
                  {row.recentCount === null ? (
                    <span className="text-[13px] text-fg-subtle">——</span>
                  ) : (
                    <Hit positive={row.recentPositive!} count={row.recentCount} />
                  )}
                </Td>
                <Td className="hidden text-right sm:table-cell">
                  <span data-numeric className="text-[13px] tabular-nums text-fg-subtle">
                    {row.allStdDev.toFixed(2)}%
                  </span>
                </Td>
                <Num value={row.thisYear} className="pr-4" />
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  );
}

/**
 * The hit rate carries its own denominator. "8/21" says something "38%" does
 * not: how many chances the pattern actually had.
 */
function Hit({ positive, count }: { positive: number; count: number }) {
  const share = count === 0 ? 0 : positive / count;
  const strong = share >= 0.7 || share <= 0.3;

  return (
    <span
      data-numeric
      className={cn(
        'text-[13px] tabular-nums',
        strong && count >= 8 ? 'font-medium text-fg' : 'text-fg-muted'
      )}
    >
      {positive}/{count}
    </span>
  );
}

function Num({ value, className }: { value: number | null; className?: string }) {
  return (
    <Td className={cn('text-right', className)}>
      {value === null ? (
        <span className="text-[13px] text-fg-subtle">——</span>
      ) : (
        <span
          data-numeric
          className={cn(
            'text-[13px] tabular-nums',
            value > 0 ? 'text-pos' : value < 0 ? 'text-neg' : 'text-fg-muted'
          )}
        >
          {value > 0 ? '+' : ''}
          {value.toFixed(2)}%
        </span>
      )}
    </Td>
  );
}

function Th({ children, className }: { children?: React.ReactNode; className?: string }) {
  return (
    <th
      className={cn(
        'px-3 py-2.5 text-[11px] font-medium uppercase tracking-wider text-fg-subtle',
        className
      )}
    >
      {children}
    </th>
  );
}

function Td({ children, className }: { children?: React.ReactNode; className?: string }) {
  return <td className={cn('px-3 py-2.5 align-middle', className)}>{children}</td>;
}
