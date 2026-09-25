'use client';

import { useActionState } from 'react';
import { useFormStatus } from 'react-dom';
import { useLocale, useTranslations } from 'next-intl';
import { Loader2, Play } from 'lucide-react';
import { runSyncAction, type RunSyncState } from '@/lib/admin/actions';
import { cn } from '@/lib/utils';

/**
 * Runs one scheduler tick on demand.
 *
 * The click posts to a Server Action, so the bearer token stays in the httpOnly
 * cookie. Everything shown afterwards is the API's own tick result — this
 * component never guesses what happened.
 */
export function SyncRunButton() {
  const t = useTranslations('admin');
  const locale = useLocale();
  const [state, action] = useActionState<RunSyncState, FormData>(runSyncAction, {});

  return (
    <form action={action} className="space-y-4">
      <input type="hidden" name="locale" value={locale} />
      <div className="flex flex-wrap items-center gap-3">
        <Submit label={t('run')} pending={t('running')} />
        <p className="text-[12px] text-fg-muted">{t('runHint')}</p>
      </div>

      {state.error && (
        <p className="rounded-[10px] border border-neg/25 bg-neg/10 px-4 py-3 text-[13px] text-neg">
          {t(`error.${state.error}`)}
        </p>
      )}

      {state.result && <TickResult result={state.result} />}
    </form>
  );
}

function Submit({ label, pending }: { label: string; pending: string }) {
  // useFormStatus reads the enclosing form, so the disabled state cannot drift
  // from whether the action is actually in flight.
  const status = useFormStatus();

  return (
    <button
      type="submit"
      disabled={status.pending}
      className={cn(
        'inline-flex items-center gap-2 rounded-lg px-3.5 py-2 text-[13px] font-medium transition-ui',
        'bg-accent/15 text-accent ring-1 ring-inset ring-accent/30',
        'hover:bg-accent/25 disabled:cursor-not-allowed disabled:opacity-60'
      )}
    >
      {status.pending ? (
        <Loader2 className="size-3.5 animate-spin" aria-hidden />
      ) : (
        <Play className="size-3.5" aria-hidden />
      )}
      {status.pending ? pending : label}
    </button>
  );
}

function TickResult({ result }: { result: NonNullable<RunSyncState['result']> }) {
  const t = useTranslations('admin');
  const changed = result.sources.filter((s) => s.rowsChanged > 0);
  const failed = result.sources.filter((s) => !s.succeeded);

  return (
    <div className="space-y-3 rounded-[10px] border border-line bg-canvas px-4 py-3.5">
      <div className="flex flex-wrap gap-x-6 gap-y-1.5 text-[13px]">
        <Stat label={t('tickPolled')} value={String(result.sources.length)} />
        <Stat label={t('tickChanged')} value={String(changed.length)} />
        <Stat
          label={t('tickFailed')}
          value={String(failed.length)}
          tone={failed.length > 0 ? 'neg' : undefined}
        />
        <Stat
          label={t('tickRescored')}
          value={result.recalculated ? String(result.assetsScored) : '—'}
        />
      </div>

      {/* An empty tick is the common case and needs saying, or a button that
          did exactly what it should reads as a button that did nothing. */}
      {result.sources.length === 0 && (
        <p className="text-[12px] text-fg-muted">{t('tickNothingDue')}</p>
      )}

      {changed.length > 0 && (
        <ul className="space-y-1 text-[12px] text-fg-muted">
          {changed.map((s) => (
            <li key={`${s.sourceCode}:${s.sourceCurrency}`} data-numeric className="font-mono">
              {s.sourceCode}
              {s.sourceCurrency ? ` · ${s.sourceCurrency}` : ''}
              <span className="text-pos"> +{s.rowsChanged}</span>
            </li>
          ))}
        </ul>
      )}

      {failed.map((s) => (
        <p
          key={`${s.sourceCode}:${s.sourceCurrency}`}
          className="text-[12px] text-neg"
          title={s.error ?? undefined}
        >
          <span className="font-mono">
            {s.sourceCode}
            {s.sourceCurrency ? ` · ${s.sourceCurrency}` : ''}
          </span>{' '}
          — {s.error ?? t('error.unavailable')}
        </p>
      ))}
    </div>
  );
}

function Stat({ label, value, tone }: { label: string; value: string; tone?: 'neg' }) {
  return (
    <span className="flex items-baseline gap-1.5">
      <span className="text-[11px] uppercase tracking-wider text-fg-subtle">{label}</span>
      <span
        data-numeric
        className={cn('font-medium tabular-nums', tone === 'neg' ? 'text-neg' : 'text-fg')}
      >
        {value}
      </span>
    </span>
  );
}
