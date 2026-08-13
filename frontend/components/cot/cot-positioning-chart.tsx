'use client';

import { useLocale, useTranslations } from 'next-intl';
import {
  Bar,
  CartesianGrid,
  ComposedChart,
  Line,
  ReferenceLine,
  ResponsiveContainer,
  Tooltip,
  XAxis,
  YAxis,
} from 'recharts';
import type { CotWeekView } from '@/lib/data/types';

/**
 * Both speculative legs, stacked, with the long share drawn over them.
 *
 * The bars are absolute contracts on the right axis and the line is a
 * percentage on the left, which is the convention COT charts use — and the one
 * place this chart can mislead, because the 50% line does NOT cut the bars in
 * half. It answers a different question: the bar height is how many speculators
 * are committed at all, the line is which way. A week of heavy two-sided
 * positioning and a quiet week can share a long share of 55%; only the bars
 * separate them.
 */
export function CotPositioningChart({
  weeks,
  formatDate,
}: {
  weeks: CotWeekView[];
  formatDate: (iso: string) => string;
}) {
  const t = useTranslations('cot');
  const locale = useLocale();

  const contracts = new Intl.NumberFormat(locale === 'mn' ? 'mn-MN' : 'en-GB');

  const LABEL: Record<string, string> = {
    long: t('longPositions'),
    short: t('shortPositions'),
    longShare: t('longShare'),
  };

  return (
    <div className="h-[340px]">
      <ResponsiveContainer width="100%" height="100%">
        {/* ComposedChart, not BarChart: BarChart renders only Bar children, so
            the long-share Line silently disappeared — two bars, no line, no
            error. Mixed charts must be composed. */}
        <ComposedChart data={weeks} margin={{ top: 8, right: 8, bottom: 0, left: 0 }} barCategoryGap={1}>
          <CartesianGrid stroke="var(--line)" strokeDasharray="3 3" vertical={false} />
          <XAxis
            dataKey="reportDate"
            tickFormatter={formatDate}
            tick={{ fill: 'var(--fg-subtle)', fontSize: 11 }}
            tickLine={false}
            axisLine={{ stroke: 'var(--line)' }}
            minTickGap={48}
          />
          {/* Left: the share line. Pinned to 0–100 so the neutral line sits in
              the same place in every market, making two charts comparable. */}
          <YAxis
            yAxisId="share"
            domain={[0, 100]}
            ticks={[0, 25, 50, 75, 100]}
            tickFormatter={(v: number) => `${v}%`}
            tick={{ fill: 'var(--fg-subtle)', fontSize: 11 }}
            tickLine={false}
            axisLine={false}
            width={44}
          />
          {/* Right: contracts, in thousands to keep the axis readable. */}
          <YAxis
            yAxisId="contracts"
            orientation="right"
            tickFormatter={(v: number) => `${Math.round(v / 1000)}K`}
            tick={{ fill: 'var(--fg-subtle)', fontSize: 11 }}
            tickLine={false}
            axisLine={false}
            width={52}
          />
          <Tooltip
            cursor={{ fill: 'var(--surface-2)', opacity: 0.5 }}
            contentStyle={{
              background: 'var(--surface)',
              border: '1px solid var(--line)',
              borderRadius: 8,
              fontSize: 12,
              color: 'var(--fg)',
            }}
            labelFormatter={(iso) => formatDate(String(iso))}
            formatter={(value, name) => [
              name === 'longShare'
                ? `${Number(value).toFixed(2)}%`
                : contracts.format(Number(value)),
              LABEL[String(name)] ?? String(name),
            ]}
          />
          {/* The one line that matters: above it speculators lean long. */}
          <ReferenceLine
            yAxisId="share"
            y={50}
            stroke="var(--fg-subtle)"
            strokeDasharray="4 4"
          />
          <Bar
            yAxisId="contracts"
            dataKey="long"
            stackId="legs"
            fill="var(--pos)"
            fillOpacity={0.75}
            isAnimationActive={false}
          />
          <Bar
            yAxisId="contracts"
            dataKey="short"
            stackId="legs"
            fill="var(--neg)"
            fillOpacity={0.75}
            isAnimationActive={false}
          />
          {/* Stepped, not smoothed: the reading holds flat for a week and then
              jumps on the next report. A curve would draw days that no report
              covers. */}
          <Line
            yAxisId="share"
            type="stepAfter"
            dataKey="longShare"
            stroke="var(--warn)"
            strokeWidth={1.75}
            dot={false}
            isAnimationActive={false}
            connectNulls={false}
          />
        </ComposedChart>
      </ResponsiveContainer>
    </div>
  );
}
