'use client';

import { useTranslations } from 'next-intl';
import {
  Area,
  AreaChart,
  CartesianGrid,
  ReferenceLine,
  ResponsiveContainer,
  Tooltip,
  XAxis,
  YAxis,
} from 'recharts';
import type { CotPointView } from '@/lib/data/types';

/**
 * Net positioning over time — the exact series the scoring engine reads.
 *
 * Kept alongside the two-legged chart rather than replaced by it: the badge on
 * this page is computed from this line's percentile, and a page whose only
 * chart showed something else would leave the reader unable to see where the
 * score came from.
 */
export function CotDetailChart({
  history,
  formatDate,
}: {
  history: CotPointView[];
  formatDate: (iso: string) => string;
}) {
  const t = useTranslations('cot');

  const latestPositive = (history.at(-1)?.net ?? 0) >= 0;
  const stroke = latestPositive ? 'var(--pos)' : 'var(--neg)';

  return (
    <div className="h-[240px]">
      <ResponsiveContainer width="100%" height="100%">
        <AreaChart data={history} margin={{ top: 8, right: 8, bottom: 0, left: 0 }}>
          <defs>
            <linearGradient id="cot-detail-fill" x1="0" y1="0" x2="0" y2="1">
              <stop offset="0%" stopColor={stroke} stopOpacity={0.22} />
              <stop offset="100%" stopColor={stroke} stopOpacity={0} />
            </linearGradient>
          </defs>
          <CartesianGrid stroke="var(--line)" strokeDasharray="3 3" vertical={false} />
          <XAxis
            dataKey="period"
            tickFormatter={formatDate}
            tick={{ fill: 'var(--fg-subtle)', fontSize: 11 }}
            tickLine={false}
            axisLine={{ stroke: 'var(--line)' }}
            minTickGap={48}
          />
          <YAxis
            tickFormatter={(v: number) => `${v}K`}
            tick={{ fill: 'var(--fg-subtle)', fontSize: 11 }}
            tickLine={false}
            axisLine={false}
            width={52}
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
            formatter={(value) => [`${Number(value).toFixed(1)}K`, t('netShort')]}
          />
          {/* Zero is the story: which side of flat the speculators sit on. */}
          <ReferenceLine y={0} stroke="var(--line-strong)" strokeDasharray="4 4" />
          <Area
            type="monotone"
            dataKey="net"
            stroke={stroke}
            strokeWidth={1.75}
            fill="url(#cot-detail-fill)"
            isAnimationActive={false}
            dot={false}
          />
        </AreaChart>
      </ResponsiveContainer>
    </div>
  );
}
