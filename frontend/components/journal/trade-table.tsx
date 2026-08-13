'use client';

import { useMemo, useState } from 'react';
import { useTranslations } from 'next-intl';
import { Link } from '@/i18n/routing';
import { cn } from '@/lib/utils';
import {
  DirectionBadge,
  EmotionBadge,
  IncompleteFlag,
  OutcomeBadge,
} from './journal-badges';
import type { EmotionKind, TradeOutcome } from '@/lib/journal/types';

export interface TradeRow {
  id: string;
  symbol: string;
  direction: 'buy' | 'sell';
  volume: number;
  outcome: TradeOutcome;
  netPnl: number;
  pnlLabel: string;
  riskLabel: string;
  emotionBefore: EmotionKind | null;
  strategyLabel: string | null;
  hasPreTradeRecord: boolean;
  openedLabel: string;
  dayLabel: string;
}

type Filter = 'all' | TradeOutcome | 'needsReview';

const FILTERS: Filter[] = ['all', 'win', 'loss', 'needsReview'];

export function TradeTable({ rows }: { rows: TradeRow[] }) {
  const t = useTranslations('journal');
  const [filter, setFilter] = useState<Filter>('all');

  const visible = useMemo(
    () =>
      rows.filter((row) => {
        if (filter === 'all') return true;
        if (filter === 'needsReview') return !row.hasPreTradeRecord;
        return row.outcome === filter;
      }),
    [rows, filter]
  );

  return (
    <div className="overflow-hidden rounded-[12px] border border-line bg-surface">
      <div className="sticky top-14 z-20 flex flex-wrap items-center gap-2 border-b border-line bg-surface/95 px-4 py-3 backdrop-blur-sm">
        {FILTERS.map((option) => (
          <button
            key={option}
            type="button"
            onClick={() => setFilter(option)}
            className={cn(
              'rounded-lg px-3 py-1.5 text-[13px] font-medium transition-ui',
              filter === option
                ? 'bg-accent/15 text-accent ring-1 ring-inset ring-accent/30'
                : 'text-fg-muted hover:bg-surface-2 hover:text-fg'
            )}
          >
            {option === 'all'
              ? t('allTrades')
              : option === 'needsReview'
                ? t('filterNeedsReview')
                : t(option)}
          </button>
        ))}
        <span data-numeric className="ml-auto text-[12px] tabular-nums text-fg-subtle">
          {t('tradeCount', { count: visible.length })}
        </span>
      </div>

      <div className="overflow-x-auto">
        <table className="w-full border-collapse text-left">
          <thead>
            <tr className="border-b border-line">
              <Th className="min-w-[150px] pl-4">{t('opened')}</Th>
              <Th className="min-w-[130px]">{t('strategy')}</Th>
              <Th className="min-w-[90px]">{t('direction')}</Th>
              <Th className="min-w-[110px] text-right">{t('pnl')}</Th>
              <Th className="hidden min-w-[80px] text-right lg:table-cell">{t('risk')}</Th>
              <Th className="hidden min-w-[120px] md:table-cell">{t('emotionBefore')}</Th>
              <Th className="min-w-[100px]">{t('outcome')}</Th>
              <Th className="w-10 pr-4" />
            </tr>
          </thead>
          <tbody>
            {visible.map((row) => (
              <tr key={row.id} className="group border-b border-line last:border-0">
                <Td className="pl-4">
                  <Link href={`/journal/${row.id}`} className="block outline-none">
                    <span className="block font-mono text-[13px] font-medium text-fg transition-ui group-hover:text-accent">
                      {row.symbol}
                    </span>
                    <span className="block text-[12px] text-fg-muted">{row.openedLabel}</span>
                  </Link>
                </Td>
                <Td>
                  {/* The flag tracks the pre-trade record, which is what the
                      filter and the summary both count. Keying it off a missing
                      strategy instead would mark a different set of rows than
                      the "incomplete" tab selects. */}
                  <span className="flex flex-wrap items-center gap-1.5">
                    {row.strategyLabel && (
                      <span className="text-[13px] text-fg-muted">{row.strategyLabel}</span>
                    )}
                    {!row.hasPreTradeRecord && <IncompleteFlag label={t('needsReview')} />}
                    {row.strategyLabel === null && row.hasPreTradeRecord && (
                      <span className="text-[13px] text-fg-subtle">——</span>
                    )}
                  </span>
                </Td>
                <Td>
                  <span className="flex items-center gap-2">
                    <DirectionBadge direction={row.direction} />
                    <span data-numeric className="text-[12px] tabular-nums text-fg-subtle">
                      {row.volume.toFixed(2)}
                    </span>
                  </span>
                </Td>
                <Td className="text-right">
                  <span
                    data-numeric
                    className={cn(
                      'text-[13px] font-medium tabular-nums',
                      row.netPnl > 0 && 'text-pos',
                      row.netPnl < 0 && 'text-neg',
                      row.netPnl === 0 && 'text-fg-muted'
                    )}
                  >
                    {row.pnlLabel}
                  </span>
                </Td>
                <Td className="hidden text-right lg:table-cell">
                  <span data-numeric className="text-[13px] tabular-nums text-fg-muted">
                    {row.riskLabel}
                  </span>
                </Td>
                <Td className="hidden md:table-cell">
                  <EmotionBadge emotion={row.emotionBefore} size="sm" />
                </Td>
                <Td>
                  <OutcomeBadge outcome={row.outcome} />
                </Td>
                <Td className="pr-4 text-right">
                  <Link
                    href={`/journal/${row.id}`}
                    className="text-[12px] text-fg-subtle transition-ui hover:text-accent"
                  >
                    {t('review')}
                  </Link>
                </Td>
              </tr>
            ))}
          </tbody>
        </table>

        {visible.length === 0 && (
          <div className="px-4 py-16 text-center">
            <p className="text-[14px] text-fg-muted">{t('empty')}</p>
          </div>
        )}
      </div>
    </div>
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
  return (
    <td className={cn('px-3 py-3 align-middle transition-ui group-hover:bg-surface-2', className)}>
      {children}
    </td>
  );
}
