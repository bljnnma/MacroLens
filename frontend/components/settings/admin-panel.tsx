import { getTranslations } from 'next-intl/server';
import { AlertTriangle, CheckCircle2, Clock, KeyRound } from 'lucide-react';
import { formatRelativeTime } from '@/lib/format';
import type { Locale } from '@/lib/mock/types';
import type { CurrentUserView, SyncScheduleView, SyncStatusView } from '@/lib/data/types';
import { cn } from '@/lib/utils';
import { SyncRunButton } from './sync-run-button';

/**
 * Operator view of the ingestion scheduler.
 *
 * Rendered on the server and never cached — `apiGetPrivate` forbids it — so
 * every load reads the live schedule table rather than a shared snapshot.
 *
 * It exists because a background job with no window is a black box, and the
 * failure this product actually suffers is a feed going quiet while its row
 * still reads as healthy. That stays invisible until coverage drops.
 */
export async function AdminPanel({
  user,
  status,
  locale,
}: {
  user: CurrentUserView;
  status: SyncStatusView;
  locale: Locale;
}) {
  const t = await getTranslations('admin');
  const now = new Date();

  const attention = status.schedules
    .filter((s) => s.isOverdue || s.consecutiveFailures > 0)
    .sort((a, b) => b.consecutiveFailures - a.consecutiveFailures);

  return (
    <section className="space-y-6 border-t border-line pt-8">
      <header>
        <h2 className="text-[15px] font-semibold text-fg">{t('title')}</h2>
        <p className="mt-1 text-[13px] text-fg-muted">{t('subtitle')}</p>
        <p data-numeric className="mt-2 font-mono text-[12px] text-fg-subtle">
          {user.email} · {user.roles.join(', ') || t('noRoles')}
        </p>
      </header>

      <div className="grid grid-cols-2 gap-3 sm:grid-cols-4">
        <Card
          icon={<KeyRound className="size-3.5" aria-hidden />}
          label={t('providerKey')}
          value={status.providerConfigured ? t('configured') : t('missing')}
          tone={status.providerConfigured ? 'pos' : 'neg'}
          hint={t('providerKeyHint')}
        />
        <Card
          icon={<Clock className="size-3.5" aria-hidden />}
          label={t('sources')}
          value={String(status.schedules.length)}
        />
        <Card
          icon={<AlertTriangle className="size-3.5" aria-hidden />}
          label={t('overdue')}
          value={String(status.overdueCount)}
          tone={status.overdueCount > 0 ? 'warn' : undefined}
          hint={t('overdueHint')}
        />
        <Card
          icon={<CheckCircle2 className="size-3.5" aria-hidden />}
          label={t('failing')}
          value={String(status.failingCount)}
          tone={status.failingCount > 0 ? 'neg' : undefined}
        />
      </div>

      <div className="rounded-[12px] border border-line bg-surface p-5">
        <h3 className="text-[13px] font-semibold uppercase tracking-wider text-fg-subtle">
          {t('runTitle')}
        </h3>
        <div className="mt-4">
          <SyncRunButton />
        </div>
      </div>

      {attention.length > 0 && (
        <div className="rounded-[12px] border border-warn/25 bg-warn/5 p-5">
          <h3 className="text-[13px] font-semibold uppercase tracking-wider text-warn">
            {t('attentionTitle')}
          </h3>
          <ul className="mt-3 space-y-2">
            {attention.map((s) => (
              <li key={rowKey(s)} className="text-[13px]">
                <span data-numeric className="font-mono text-fg">
                  {rowLabel(s)}
                </span>{' '}
                <span className="text-fg-muted">
                  {s.consecutiveFailures > 0
                    ? t('failedTimes', { count: s.consecutiveFailures })
                    : t('quietSince', {
                        time: s.lastChangeAt
                          ? formatRelativeTime(s.lastChangeAt, now, locale)
                          : '——',
                      })}
                </span>
                {s.lastError && (
                  <span className="mt-0.5 block text-[12px] text-neg">{s.lastError}</span>
                )}
              </li>
            ))}
          </ul>
        </div>
      )}

      <div className="overflow-hidden rounded-[12px] border border-line bg-surface">
        <div className="border-b border-line px-5 py-4">
          <h3 className="text-[13px] font-semibold uppercase tracking-wider text-fg-subtle">
            {t('scheduleTitle')}
          </h3>
        </div>
        <div className="max-h-[560px] overflow-auto">
          <table className="w-full border-collapse text-[12px]">
            <thead className="sticky top-0 z-10 bg-surface-2 text-fg-subtle">
              <tr>
                <Th align="left">{t('col.source')}</Th>
                <Th align="left">{t('col.cadence')}</Th>
                <Th>{t('col.every')}</Th>
                <Th align="left">{t('col.nextDue')}</Th>
                <Th align="left">{t('col.lastSuccess')}</Th>
                <Th align="left">{t('col.lastChange')}</Th>
                <Th>{t('col.failures')}</Th>
              </tr>
            </thead>
            <tbody>
              {status.schedules.map((s) => (
                <tr key={rowKey(s)} className="border-t border-line/60 hover:bg-surface-2/60">
                  <Td align="left">
                    <span className="font-mono text-fg">{rowLabel(s)}</span>
                    {s.isOverdue && (
                      <span className="ml-2 rounded bg-warn/15 px-1.5 py-0.5 text-[10px] font-semibold uppercase tracking-wider text-warn">
                        {t('overdueBadge')}
                      </span>
                    )}
                  </Td>
                  <Td align="left" className="text-fg-muted">
                    {t(`cadence.${s.cadence}`)}
                  </Td>
                  <Td className="text-fg-muted">{t('hours', { count: s.checkIntervalHours })}</Td>
                  <Td align="left" className="text-fg-muted">
                    {formatRelativeTime(s.nextDueAt, now, locale)}
                  </Td>
                  <Td align="left" className="text-fg-muted">
                    {s.lastSuccessAt ? formatRelativeTime(s.lastSuccessAt, now, locale) : '——'}
                  </Td>
                  {/* Distinct from a successful poll: a monthly source answers
                      sixty times between prints, and only the gap since the last
                      CHANGE says whether a feed has gone quiet. */}
                  <Td align="left" className="text-fg-muted">
                    {s.lastChangeAt ? formatRelativeTime(s.lastChangeAt, now, locale) : '——'}
                  </Td>
                  <Td className={s.consecutiveFailures > 0 ? 'text-neg' : 'text-fg-subtle'}>
                    {s.consecutiveFailures || '—'}
                  </Td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </div>
    </section>
  );
}

function rowKey(s: SyncScheduleView) {
  return `${s.sourceKind}:${s.sourceCode}:${s.sourceCurrency}`;
}

function rowLabel(s: SyncScheduleView) {
  return s.sourceCurrency ? `${s.sourceCode} · ${s.sourceCurrency}` : s.sourceCode;
}

function Card({
  icon,
  label,
  value,
  tone,
  hint,
}: {
  icon: React.ReactNode;
  label: string;
  value: string;
  tone?: 'pos' | 'neg' | 'warn';
  hint?: string;
}) {
  return (
    <div className="rounded-[12px] border border-line bg-surface p-4" title={hint}>
      <span className="flex items-center gap-1.5 text-[11px] font-medium uppercase tracking-wider text-fg-subtle">
        {icon}
        {label}
      </span>
      <span
        data-numeric
        className={cn(
          'mt-1.5 block text-[18px] font-semibold tabular-nums',
          tone === 'pos' && 'text-pos',
          tone === 'neg' && 'text-neg',
          tone === 'warn' && 'text-warn',
          !tone && 'text-fg'
        )}
      >
        {value}
      </span>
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
  className,
}: {
  children: React.ReactNode;
  align?: 'left' | 'right';
  className?: string;
}) {
  return (
    <td
      className={cn(
        'whitespace-nowrap px-3 py-2 tabular-nums',
        align === 'left' ? 'text-left' : 'text-right',
        className
      )}
    >
      {children}
    </td>
  );
}
