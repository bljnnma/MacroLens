'use client';

import { useLocale, useTranslations } from 'next-intl';
import type { CotWeekView } from '@/lib/data/types';
import { cn } from '@/lib/utils';

/**
 * The numbers behind the chart, newest first.
 *
 * A chart of 261 bars answers "what is the shape"; it cannot answer "what
 * changed last week, exactly". The table is deliberately plain — every column
 * is either a stored leg or a subtraction of two, so a reader can check any
 * cell against the CFTC's own release.
 */
export function CotWeekTable({
  weeks,
  formatDate,
}: {
  weeks: CotWeekView[];
  formatDate: (iso: string) => string;
}) {
  const t = useTranslations('cot');
  const locale = useLocale();

  const contracts = new Intl.NumberFormat(locale === 'mn' ? 'mn-MN' : 'en-GB');

  const signed = (value: number | null, digits = 0) =>
    value === null
      ? '——'
      : `${value > 0 ? '+' : ''}${digits ? value.toFixed(digits) : contracts.format(value)}`;

  const rows = [...weeks].reverse();

  return (
    <div className="overflow-hidden rounded-[12px] border border-line bg-surface">
      <div className="flex items-baseline justify-between gap-3 border-b border-line px-5 py-4">
        <h2 className="text-[13px] font-semibold uppercase tracking-wider text-fg-subtle">
          {t('tableTitle')}
        </h2>
        <span data-numeric className="font-mono text-[11px] text-fg-subtle">
          {t('weekCount', { count: rows.length })}
        </span>
      </div>

      {/* Bounded height with a sticky header: the range control can put five
          years in here, and a table that pushes the page to 200 screens is not
          a table anyone reads. */}
      <div className="max-h-[520px] overflow-auto">
        <table className="w-full border-collapse text-[12px]">
          <thead className="sticky top-0 z-10 bg-surface-2">
            <tr className="text-fg-subtle">
              <Th align="left">{t('col.date')}</Th>
              <Th>{t('col.shareChange')}</Th>
              <Th>{t('col.long')}</Th>
              <Th>{t('col.short')}</Th>
              <Th>{t('col.longChange')}</Th>
              <Th>{t('col.shortChange')}</Th>
              <Th>{t('col.longShare')}</Th>
              <Th>{t('col.shortShare')}</Th>
              <Th>{t('col.net')}</Th>
            </tr>
          </thead>
          <tbody>
            {rows.map((week) => (
              <tr key={week.reportDate} className="border-t border-line/60 hover:bg-surface-2/60">
                <Td align="left" className="whitespace-nowrap text-fg-muted">
                  {formatDate(week.reportDate)}
                </Td>
                <Td tone={week.longShareChange}>
                  {week.longShareChange === null ? '——' : `${signed(week.longShareChange, 2)}pp`}
                </Td>
                <Td className="text-pos">{contracts.format(week.long)}</Td>
                <Td className="text-neg">{contracts.format(week.short)}</Td>
                <Td tone={week.longChange}>{signed(week.longChange)}</Td>
                {/* Shorts growing is a bearish move, so the tone is inverted:
                    the colour tracks what the change means, not its sign. */}
                <Td tone={week.shortChange === null ? null : -week.shortChange}>
                  {signed(week.shortChange)}
                </Td>
                <Td>{week.longShare === null ? '——' : `${week.longShare.toFixed(2)}%`}</Td>
                <Td>{week.shortShare === null ? '——' : `${week.shortShare.toFixed(2)}%`}</Td>
                <Td tone={week.net} className="font-medium">
                  {signed(week.net)}
                </Td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  );
}

function Th({ children, align = 'right' }: { children: React.ReactNode; align?: 'left' | 'right' }) {
  return (
    <th
      scope="col"
      className={cn(
        'whitespace-nowrap px-3 py-2.5 text-[11px] font-medium uppercase tracking-wider',
        align === 'left' ? 'text-left' : 'text-right'
      )}
    >
      {children}
    </th>
  );
}

function Td({
  children,
  align = 'right',
  tone,
  className,
}: {
  children: React.ReactNode;
  align?: 'left' | 'right';
  tone?: number | null;
  className?: string;
}) {
  return (
    <td
      data-numeric
      className={cn(
        'whitespace-nowrap px-3 py-2 tabular-nums',
        align === 'left' ? 'text-left' : 'text-right',
        tone === undefined || tone === null || tone === 0
          ? 'text-fg'
          : tone > 0
            ? 'text-pos'
            : 'text-neg',
        className
      )}
    >
      {children}
    </td>
  );
}
