import { getTranslations, setRequestLocale } from 'next-intl/server';
import { FlaskConical } from 'lucide-react';
import {
  MIN_SAMPLE_FOR_RATE,
  fetchJournalCatalogue,
  fetchJournalSummary,
  fetchJournalTrades,
  journalMode,
} from '@/lib/data/journal';
import { hasPreTradeRecord, outcomeOf } from '@/lib/journal/types';
import { formatMoney, formatRiskPercent } from '@/lib/journal/format';
import { formatDateInZone, formatPercent, formatTimeInZone } from '@/lib/format';
import { t as tx } from '@/lib/localized';
import type { Locale } from '@/lib/mock/types';
import { PageHeader, MetricCard } from '@/components/data/section';
import { QuickEntry } from '@/components/journal/quick-entry';
import { TradeTable, type TradeRow } from '@/components/journal/trade-table';

export default async function JournalPage({
  params,
}: {
  params: Promise<{ locale: string }>;
}) {
  const { locale } = await params;
  setRequestLocale(locale);
  const t = await getTranslations('journal');
  const lang = locale as Locale;

  const [trades, summary, catalogue] = await Promise.all([
    fetchJournalTrades(),
    fetchJournalSummary(),
    fetchJournalCatalogue(),
  ]);

  const strategyName = new Map(
    catalogue.strategies.map((s) => [s.id, tx(s.name, lang)] as const)
  );

  const rows: TradeRow[] = trades.map(({ trade, journal }) => ({
    id: trade.id,
    symbol: trade.symbol,
    direction: trade.direction,
    volume: trade.volume,
    outcome: outcomeOf(trade),
    netPnl: trade.netPnl,
    pnlLabel: formatMoney(trade.netPnl, lang),
    riskLabel: formatRiskPercent(trade.riskPercent),
    emotionBefore: journal.emotionBefore,
    strategyLabel: journal.strategyId ? (strategyName.get(journal.strategyId) ?? null) : null,
    hasPreTradeRecord: hasPreTradeRecord(journal),
    openedLabel: `${formatDateInZone(trade.openedAt, lang)} · ${formatTimeInZone(trade.openedAt, lang)}`,
    dayLabel: formatDateInZone(trade.openedAt, lang),
  }));

  return (
    <div className="space-y-8">
      <PageHeader
        title={t('title')}
        subtitle={t('subtitle')}
        action={
          <QuickEntry
            symbols={[...new Set(trades.map((row) => row.trade.symbol))].sort()}
            checklist={catalogue.checklist.items.map((item) => ({
              id: item.id,
              label: tx(item.label, lang),
            }))}
            readOnly={journalMode() === 'demo'}
          />
        }
      />

      {journalMode() === 'demo' && (
        <p className="flex items-start gap-2.5 rounded-lg border border-warn/30 bg-warn/10 px-3.5 py-3 text-[13px] text-warn">
          <FlaskConical className="mt-0.5 size-4 shrink-0" aria-hidden />
          <span>
            <strong className="font-semibold">{t('demoBadge')}.</strong> {t('demoHint')}
          </span>
        </p>
      )}

      <section className="grid grid-cols-1 gap-4 sm:grid-cols-2 xl:grid-cols-4">
        <MetricCard
          label={t('netPnl')}
          value={formatMoney(summary.netPnl, lang)}
          detail={t('tradeCount', { count: summary.tradeCount })}
          tone={summary.netPnl > 0 ? 'pos' : summary.netPnl < 0 ? 'neg' : undefined}
        />
        <MetricCard
          label={t('winRate')}
          // Null below the sample floor, and the card says why rather than
          // showing a percentage that is really a coin flip.
          value={summary.winRate === null ? t('notEnoughData') : formatPercent(summary.winRate)}
          detail={
            summary.winRate === null
              ? t('notEnoughDataHint', { min: MIN_SAMPLE_FOR_RATE })
              : `${summary.winCount}W · ${summary.lossCount}L`
          }
        />
        <MetricCard
          label={t('journaled')}
          value={formatPercent(summary.journaledShare)}
          detail={t('needsReviewHint')}
        />
        <MetricCard
          label={t('checklistAdherence')}
          value={
            summary.checklistAdherence === null
              ? '——'
              : formatPercent(summary.checklistAdherence)
          }
          detail={t('checklist')}
        />
      </section>

      <TradeTable rows={rows} />
    </div>
  );
}
