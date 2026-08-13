import { useTranslations } from 'next-intl';
import { cn } from '@/lib/utils';
import { RISKY_EMOTIONS, type EmotionKind, type Level, type TradeOutcome } from '@/lib/journal/types';

/**
 * Emotion is shown as a stated fact, not a judgement — except that the four the
 * product treats as warning signs are tinted, because the whole point of asking
 * is that the trader eventually notices the pattern themselves.
 */
export function EmotionBadge({
  emotion,
  size = 'md',
}: {
  emotion: EmotionKind | null;
  size?: 'sm' | 'md';
}) {
  const t = useTranslations('journal');

  if (!emotion) {
    return <span className="text-[13px] text-fg-subtle">——</span>;
  }

  const risky = RISKY_EMOTIONS.includes(emotion);

  return (
    <span
      className={cn(
        'inline-flex items-center rounded-md font-medium ring-1 ring-inset',
        size === 'sm' ? 'px-1.5 py-0.5 text-[11px]' : 'px-2 py-1 text-[12px]',
        risky
          ? 'bg-neg/10 text-neg ring-neg/25'
          : 'bg-pos/10 text-pos ring-pos/25'
      )}
    >
      {t(`emotion.${emotion}`)}
    </span>
  );
}

export function OutcomeBadge({ outcome }: { outcome: TradeOutcome }) {
  const t = useTranslations('journal');

  return (
    <span
      className={cn(
        'inline-flex items-center rounded-md px-2 py-1 text-[12px] font-medium ring-1 ring-inset',
        outcome === 'win' && 'bg-pos/10 text-pos ring-pos/25',
        outcome === 'loss' && 'bg-neg/10 text-neg ring-neg/25',
        outcome === 'breakeven' && 'bg-surface-2 text-fg-muted ring-line'
      )}
    >
      {t(outcome)}
    </span>
  );
}

export function DirectionBadge({ direction }: { direction: 'buy' | 'sell' }) {
  const t = useTranslations('journal');

  return (
    <span
      className={cn(
        'inline-flex items-center rounded-md px-1.5 py-0.5 font-mono text-[11px] font-medium uppercase ring-1 ring-inset',
        direction === 'buy'
          ? 'bg-pos/10 text-pos ring-pos/25'
          : 'bg-neg/10 text-neg ring-neg/25'
      )}
    >
      {t(direction)}
    </span>
  );
}

/**
 * Five dots rather than a number: the value is self-reported and coarse, and a
 * numeral invites arithmetic the scale does not support.
 */
export function LevelMeter({ level, tone = 'neutral' }: { level: Level | null; tone?: 'neutral' | 'warn' }) {
  if (level === null) return <span className="text-[13px] text-fg-subtle">——</span>;

  return (
    <span className="inline-flex items-center gap-1" aria-label={`${level} / 5`}>
      {[1, 2, 3, 4, 5].map((step) => (
        <span
          key={step}
          className={cn(
            'size-1.5 rounded-full',
            step <= level
              ? tone === 'warn' && level >= 4
                ? 'bg-neg'
                : 'bg-accent'
              : 'bg-line-strong'
          )}
        />
      ))}
    </span>
  );
}

export function IncompleteFlag({ label }: { label: string }) {
  return (
    <span className="inline-flex items-center rounded-md bg-warn/10 px-1.5 py-0.5 text-[11px] font-medium text-warn ring-1 ring-inset ring-warn/25">
      {label}
    </span>
  );
}
