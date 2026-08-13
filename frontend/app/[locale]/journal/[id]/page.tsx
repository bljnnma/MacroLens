import { getTranslations, setRequestLocale } from 'next-intl/server';
import { ArrowLeft, ChevronLeft, ChevronRight, Check, X } from 'lucide-react';
import { Link } from '@/i18n/routing';
import {
  fetchJournalCatalogue,
  fetchJournalTrade,
  fetchTradeNeighbours,
  journalMode,
} from '@/lib/data/journal';
import { outcomeOf, sessionsAt, type JournalTrade } from '@/lib/journal/types';
import {
  formatDuration,
  formatMoney,
  formatPrice,
  formatRiskPercent,
  priceDigits,
} from '@/lib/journal/format';
import { formatDateInZone, formatTimeInZone } from '@/lib/format';
import { t as tx } from '@/lib/localized';
import type { Locale } from '@/lib/mock/types';
import { cn } from '@/lib/utils';
import {
  DirectionBadge,
  EmotionBadge,
  IncompleteFlag,
  LevelMeter,
  OutcomeBadge,
} from '@/components/journal/journal-badges';

export default async function TradeReviewPage({
  params,
}: {
  params: Promise<{ locale: string; id: string }>;
}) {
  const { locale, id } = await params;
  setRequestLocale(locale);
  const t = await getTranslations('journal');
  const tc = await getTranslations('common');
  const ts = await getTranslations('sessions');
  const lang = locale as Locale;

  const [row, neighbours, catalogue] = await Promise.all([
    fetchJournalTrade(id),
    fetchTradeNeighbours(id),
    fetchJournalCatalogue(),
  ]);

  if (!row) {
    return (
      <div className="py-24 text-center">
        <h1 className="text-[18px] font-semibold text-fg">{t('notFound')}</h1>
        <p className="mt-2 text-[14px] text-fg-muted">{t('notFoundHint')}</p>
        <Link href="/journal" className="mt-6 inline-block text-[14px] text-accent hover:underline">
          {t('backToJournal')}
        </Link>
      </div>
    );
  }

  const { trade, journal } = row;
  const digits = priceDigits(trade.entryPrice);
  const strategy = catalogue.strategies.find((s) => s.id === journal.strategyId);
  const sessions = sessionsAt(trade.openedAt);

  const mistakes = journal.mistakeTags
    .map((code) => catalogue.mistakeTags.find((tag) => tag.code === code))
    .filter((tag) => tag !== undefined);

  return (
    <div className="space-y-8">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <Link
          href="/journal"
          className="inline-flex items-center gap-1.5 text-[13px] text-fg-muted transition-ui hover:text-fg"
        >
          <ArrowLeft className="size-3.5" aria-hidden />
          {t('backToJournal')}
        </Link>

        <div className="flex items-center gap-1">
          <NeighbourLink id={neighbours.previous} label={t('previousTrade')} direction="previous" />
          <NeighbourLink id={neighbours.next} label={t('nextTrade')} direction="next" />
        </div>
      </div>

      <header className="flex flex-wrap items-start justify-between gap-4">
        <div className="min-w-0">
          <div className="flex items-center gap-2.5">
            <h1 className="font-mono text-[22px] font-semibold text-fg">{trade.symbol}</h1>
            <DirectionBadge direction={trade.direction} />
            <OutcomeBadge outcome={outcomeOf(trade)} />
          </div>
          <p className="mt-1.5 text-[13px] text-fg-muted">
            {formatDateInZone(trade.openedAt, lang)} · {formatTimeInZone(trade.openedAt, lang)} —{' '}
            {formatTimeInZone(trade.closedAt, lang)} ·{' '}
            {formatDuration(trade.openedAt, trade.closedAt, lang)}
          </p>
        </div>

        <div className="text-right">
          <div
            data-numeric
            className={cn(
              'text-[26px] font-semibold tabular-nums',
              trade.netPnl > 0 && 'text-pos',
              trade.netPnl < 0 && 'text-neg',
              trade.netPnl === 0 && 'text-fg-muted'
            )}
          >
            {formatMoney(trade.netPnl, lang)}
          </div>
          <p className="text-[12px] text-fg-subtle">
            {t('risk')} {formatRiskPercent(trade.riskPercent)}
          </p>
        </div>
      </header>

      {/* The execution facts. Imported or typed, these are not opinions. */}
      <Panel title={t('execution')}>
        <dl className="grid grid-cols-2 gap-x-6 gap-y-4 sm:grid-cols-4">
          <Fact label={t('entry')} value={formatPrice(trade.entryPrice, digits)} mono />
          <Fact label={t('exit')} value={formatPrice(trade.exitPrice, digits)} mono />
          <Fact
            label="SL"
            value={trade.stopLoss === null ? '——' : formatPrice(trade.stopLoss, digits)}
            mono
            tone={trade.stopLoss === null ? 'warn' : undefined}
          />
          <Fact
            label="TP"
            value={trade.takeProfit === null ? '——' : formatPrice(trade.takeProfit, digits)}
            mono
          />
          <Fact label={t('volume')} value={trade.volume.toFixed(2)} mono />
          <Fact label={tc('total')} value={formatMoney(trade.commission + trade.swap, lang)} mono />
          <Fact
            label={t('session')}
            value={sessions.length === 0 ? '——' : sessions.map((s) => ts(`city.${s}`)).join(' · ')}
          />
          <Fact
            label={t('source')}
            value={trade.source === 'mt5' ? t('sourceMt5') : t('sourceManual')}
            detail={trade.externalTicket ?? undefined}
          />
        </dl>
      </Panel>

      {/* The part the module actually exists for. */}
      <Panel
        title={t('psychology')}
        action={
          journal.emotionBefore === null ? <IncompleteFlag label={t('noPreTrade')} /> : undefined
        }
      >
        <dl className="grid grid-cols-2 gap-x-6 gap-y-4 sm:grid-cols-4">
          <Fact label={t('emotionBefore')} node={<EmotionBadge emotion={journal.emotionBefore} />} />
          <Fact label={t('emotionAfter')} node={<EmotionBadge emotion={journal.emotionAfter} />} />
          <Fact
            label={t('stress')}
            node={<LevelMeter level={journal.stressLevel} tone="warn" />}
          />
          <Fact label={t('confidence')} node={<LevelMeter level={journal.confidenceLevel} />} />
        </dl>

        {journal.emotionBefore === null && (
          <p className="mt-4 text-[13px] text-fg-muted">{t('needsReviewHint')}</p>
        )}
      </Panel>

      <div className="grid grid-cols-1 gap-6 lg:grid-cols-2">
        <Panel title={t('checklist')} action={<ChecklistCount row={row} />}>
          {Object.keys(journal.checklistResults).length === 0 ? (
            <p className="text-[13px] text-fg-subtle">——</p>
          ) : (
            <ul className="space-y-2">
              {catalogue.checklist.items.map((item) => {
                const ticked = journal.checklistResults[item.id];
                return (
                  <li key={item.id} className="flex items-start gap-2.5 text-[13px]">
                    {ticked ? (
                      <Check className="mt-0.5 size-3.5 shrink-0 text-pos" aria-hidden />
                    ) : (
                      <X className="mt-0.5 size-3.5 shrink-0 text-neg" aria-hidden />
                    )}
                    <span className={ticked ? 'text-fg-muted' : 'text-fg'}>
                      {tx(item.label, lang)}
                    </span>
                  </li>
                );
              })}
            </ul>
          )}
        </Panel>

        <Panel title={t('plan')}>
          <div className="space-y-4">
            <Fact
              label={t('strategy')}
              value={strategy ? tx(strategy.name, lang) : '——'}
            />
            <Fact label={t('entryReason')} value={journal.entryReason || '——'} wrap />
            <Fact label={t('selfRating')} node={<LevelMeter level={journal.selfRating} />} />
          </div>
        </Panel>
      </div>

      <Panel title={t('reflection')}>
        {journal.reflection ? (
          <p className="text-[14px] leading-relaxed text-fg">{journal.reflection}</p>
        ) : (
          <p className="text-[13px] text-fg-subtle">{t('noReflection')}</p>
        )}

        {mistakes.length > 0 && (
          <div className="mt-5 space-y-2">
            <span className="block text-[11px] font-medium uppercase tracking-wider text-fg-subtle">
              {t('mistakes')}
            </span>
            <div className="flex flex-wrap gap-1.5">
              {mistakes.map((tag) => (
                <span
                  key={tag!.code}
                  className="rounded-md bg-neg/10 px-2 py-1 text-[12px] font-medium text-neg ring-1 ring-inset ring-neg/25"
                >
                  {tx(tag!.label, lang)}
                </span>
              ))}
            </div>
          </div>
        )}

        {journalMode() === 'demo' && (
          <p className="mt-5 text-[12px] text-fg-subtle">{t('demoReadOnly')}</p>
        )}
      </Panel>
    </div>
  );
}

function NeighbourLink({
  id,
  label,
  direction,
}: {
  id: string | null;
  label: string;
  direction: 'previous' | 'next';
}) {
  const Icon = direction === 'previous' ? ChevronLeft : ChevronRight;

  if (!id) {
    return (
      <span
        aria-hidden
        className="flex size-8 items-center justify-center rounded-lg text-fg-subtle opacity-40"
      >
        <Icon className="size-4" />
      </span>
    );
  }

  return (
    <Link
      href={`/journal/${id}`}
      aria-label={label}
      title={label}
      className="flex size-8 items-center justify-center rounded-lg text-fg-muted transition-ui hover:bg-surface-2 hover:text-fg"
    >
      <Icon className="size-4" aria-hidden />
    </Link>
  );
}

function ChecklistCount({ row }: { row: JournalTrade }) {
  const answers = Object.values(row.journal.checklistResults);
  if (answers.length === 0) return null;

  const done = answers.filter(Boolean).length;

  return (
    <span
      data-numeric
      className={cn(
        'text-[12px] font-medium tabular-nums',
        done === answers.length ? 'text-pos' : 'text-warn'
      )}
    >
      {done}/{answers.length}
    </span>
  );
}

function Panel({
  title,
  action,
  children,
}: {
  title: string;
  action?: React.ReactNode;
  children: React.ReactNode;
}) {
  return (
    <section className="rounded-[12px] border border-line bg-surface p-5">
      <div className="mb-4 flex items-center justify-between gap-3">
        <h2 className="text-[13px] font-semibold uppercase tracking-wider text-fg-subtle">
          {title}
        </h2>
        {action}
      </div>
      {children}
    </section>
  );
}

function Fact({
  label,
  value,
  node,
  detail,
  mono,
  wrap,
  tone,
}: {
  label: string;
  value?: string;
  node?: React.ReactNode;
  detail?: string;
  mono?: boolean;
  wrap?: boolean;
  tone?: 'warn';
}) {
  return (
    <div className="min-w-0">
      <dt className="text-[11px] font-medium uppercase tracking-wider text-fg-subtle">{label}</dt>
      <dd className="mt-1">
        {node ?? (
          <span
            data-numeric={mono ? '' : undefined}
            className={cn(
              'text-[14px] text-fg',
              mono && 'font-mono tabular-nums',
              wrap ? 'block leading-relaxed' : 'block truncate',
              tone === 'warn' && 'text-warn'
            )}
          >
            {value}
          </span>
        )}
        {detail && <span className="mt-0.5 block text-[11px] text-fg-subtle">{detail}</span>}
      </dd>
    </div>
  );
}
