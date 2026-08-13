'use client';

import { useMemo, useState } from 'react';
import { useLocale, useTranslations } from 'next-intl';
import { cn } from '@/lib/utils';
import { formatAxisDate } from '@/lib/format';
import type { CotPointView, CotWeekView } from '@/lib/data/types';
import type { Locale } from '@/lib/mock/types';
import { CotDetailChart } from './cot-detail-chart';
import { CotPositioningChart } from './cot-positioning-chart';
import { CotWeekTable } from './cot-week-table';

type Range = '1y' | '3y' | '5y';

const WEEKS: Record<Range, number> = { '1y': 52, '3y': 156, '5y': 261 };

/**
 * Owns the range for all three views at once.
 *
 * One control rather than three: the charts and the table describe the same
 * weeks, and letting them fall out of step would invite a reader to compare a
 * five-year chart against a one-year table and conclude the data disagrees.
 *
 * Range switching is client-side only. Every week is already on the page, so a
 * narrower view must never refetch — a refetch could return a window computed
 * against different data.
 */
export function CotDetailView({
  history,
  weeks,
}: {
  history: CotPointView[];
  weeks: CotWeekView[];
}) {
  const t = useTranslations('cot');
  const locale = useLocale();
  const [range, setRange] = useState<Range>('3y');

  const visibleHistory = useMemo(() => history.slice(-WEEKS[range]), [history, range]);
  const visibleWeeks = useMemo(() => weeks.slice(-WEEKS[range]), [weeks, range]);

  const formatDate = (iso: string) =>
    formatAxisDate(iso, locale as Locale, range === '1y' ? 'day' : 'month');

  const fullDate = (iso: string) => formatAxisDate(iso, locale as Locale, 'full');

  const hasLegs = weeks.length > 0;

  return (
    <div className="space-y-4">
      <div className="flex items-center justify-end gap-1">
        {(Object.keys(WEEKS) as Range[]).map((option) => (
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

      {hasLegs && (
        <section className="rounded-[12px] border border-line bg-surface p-5">
          <div className="mb-4 flex flex-wrap items-center justify-between gap-3">
            <h2 className="text-[13px] font-semibold uppercase tracking-wider text-fg-subtle">
              {t('legsTitle')}
            </h2>
            <div className="flex flex-wrap items-center gap-x-4 gap-y-1 text-[11px] text-fg-muted">
              <Key className="bg-pos/75" label={t('longPositions')} />
              <Key className="bg-neg/75" label={t('shortPositions')} />
              <Key className="bg-warn" label={t('longShare')} />
            </div>
          </div>
          <CotPositioningChart weeks={visibleWeeks} formatDate={formatDate} />
          <p className="mt-3 text-[12px] leading-relaxed text-fg-muted">{t('legsHint')}</p>
        </section>
      )}

      <section className="rounded-[12px] border border-line bg-surface p-5">
        <h2 className="mb-4 text-[13px] font-semibold uppercase tracking-wider text-fg-subtle">
          {t('historyTitle')}
        </h2>
        <CotDetailChart history={visibleHistory} formatDate={formatDate} />
      </section>

      {hasLegs && <CotWeekTable weeks={visibleWeeks} formatDate={fullDate} />}
    </div>
  );
}

function Key({ className, label }: { className: string; label: string }) {
  return (
    <span className="flex items-center gap-1.5">
      <span className={cn('size-2 rounded-[2px]', className)} aria-hidden />
      {label}
    </span>
  );
}
