'use client';

import { useState } from 'react';
import { useTranslations } from 'next-intl';
import { Plus } from 'lucide-react';
import { Sheet, SheetContent, SheetTitle, SheetTrigger } from '@/components/ui/sheet';
import { cn } from '@/lib/utils';
import { EMOTIONS, type EmotionKind, type Level } from '@/lib/journal/types';

/**
 * The fifteen-second surface.
 *
 * Everything here is a tap: symbol, direction, emotion, two sliders, five
 * checkboxes. No free text, because typing before an entry is what stops the
 * pre-trade state from ever being captured — and an uncaptured pre-trade state
 * makes every later behavioural reading blind. Reflection belongs on the review
 * page, written when the position is closed and the pulse is normal.
 */
export function QuickEntry({
  symbols,
  checklist,
  readOnly,
}: {
  symbols: string[];
  checklist: { id: string; label: string }[];
  /** Sample mode. The form still works, it just says plainly that nothing is stored. */
  readOnly: boolean;
}) {
  const t = useTranslations('journal');
  const [open, setOpen] = useState(false);

  return (
    <Sheet open={open} onOpenChange={setOpen}>
      <SheetTrigger asChild>
        <button
          type="button"
          className="inline-flex items-center gap-2 rounded-lg bg-accent px-3 py-2 text-[13px] font-medium text-white transition-ui hover:opacity-90"
        >
          <Plus className="size-3.5" aria-hidden />
          {t('newTrade')}
        </button>
      </SheetTrigger>

      <SheetContent side="right" className="p-6">
        <SheetTitle className="text-[16px] font-semibold text-fg">{t('quickEntry')}</SheetTitle>
        <p className="mt-1 text-[13px] text-fg-muted">{t('quickEntryHint')}</p>

        {readOnly && (
          <p className="mt-4 rounded-lg border border-warn/30 bg-warn/10 px-3 py-2 text-[12px] text-warn">
            {t('demoReadOnly')}
          </p>
        )}

        <QuickEntryBody symbols={symbols} checklist={checklist} onClose={() => setOpen(false)} />
      </SheetContent>
    </Sheet>
  );
}

function QuickEntryBody({
  symbols,
  checklist,
  onClose,
}: {
  symbols: string[];
  checklist: { id: string; label: string }[];
  onClose: () => void;
}) {
  const t = useTranslations('journal');
  const tc = useTranslations('common');

  const [symbol, setSymbol] = useState(symbols[0] ?? '');
  const [direction, setDirection] = useState<'buy' | 'sell'>('buy');
  const [emotion, setEmotion] = useState<EmotionKind | null>(null);
  const [stress, setStress] = useState<Level>(3);
  const [confidence, setConfidence] = useState<Level>(3);
  const [ticked, setTicked] = useState<Record<string, boolean>>({});

  return (
    <div className="mt-6 space-y-6">
      <Group label={tc('asset')}>
        <ChipRow>
          {symbols.map((option) => (
            <Chip key={option} active={symbol === option} onClick={() => setSymbol(option)} mono>
              {option}
            </Chip>
          ))}
        </ChipRow>
      </Group>

      <Group label={t('direction')}>
        <ChipRow>
          <Chip active={direction === 'buy'} onClick={() => setDirection('buy')} tone="pos">
            {t('buy')}
          </Chip>
          <Chip active={direction === 'sell'} onClick={() => setDirection('sell')} tone="neg">
            {t('sell')}
          </Chip>
        </ChipRow>
      </Group>

      <Group label={t('emotionBefore')}>
        <ChipRow>
          {EMOTIONS.map((option) => (
            <Chip
              key={option}
              active={emotion === option}
              onClick={() => setEmotion(emotion === option ? null : option)}
            >
              {t(`emotion.${option}`)}
            </Chip>
          ))}
        </ChipRow>
      </Group>

      <Group label={t('stress')}>
        <LevelPicker value={stress} onChange={setStress} />
      </Group>

      <Group label={t('confidence')}>
        <LevelPicker value={confidence} onChange={setConfidence} />
      </Group>

      <Group label={t('checklist')}>
        <div className="space-y-1.5">
          {checklist.map((item) => (
            <label
              key={item.id}
              className="flex cursor-pointer items-center gap-2.5 rounded-lg px-2 py-1.5 text-[13px] text-fg-muted transition-ui hover:bg-surface-2"
            >
              <input
                type="checkbox"
                checked={ticked[item.id] ?? false}
                onChange={(event) =>
                  setTicked((previous) => ({ ...previous, [item.id]: event.target.checked }))
                }
                className="size-4 rounded border-line-strong accent-accent"
              />
              {item.label}
            </label>
          ))}
        </div>
      </Group>

      <div className="flex gap-2 pt-2">
        <button
          type="button"
          onClick={onClose}
          className="flex-1 rounded-lg bg-accent px-4 py-2.5 text-[14px] font-medium text-white transition-ui hover:opacity-90"
        >
          {t('save')}
        </button>
        <button
          type="button"
          onClick={onClose}
          className="rounded-lg border border-line px-4 py-2.5 text-[14px] text-fg-muted transition-ui hover:bg-surface-2 hover:text-fg"
        >
          {t('cancel')}
        </button>
      </div>
    </div>
  );
}

function Group({ label, children }: { label: string; children: React.ReactNode }) {
  return (
    <div className="space-y-2">
      <span className="block text-[11px] font-medium uppercase tracking-wider text-fg-subtle">
        {label}
      </span>
      {children}
    </div>
  );
}

function ChipRow({ children }: { children: React.ReactNode }) {
  return <div className="flex flex-wrap gap-1.5">{children}</div>;
}

function Chip({
  active,
  onClick,
  children,
  mono,
  tone = 'accent',
}: {
  active: boolean;
  onClick: () => void;
  children: React.ReactNode;
  mono?: boolean;
  tone?: 'accent' | 'pos' | 'neg';
}) {
  return (
    <button
      type="button"
      onClick={onClick}
      className={cn(
        'rounded-lg px-2.5 py-1.5 text-[13px] font-medium ring-1 ring-inset transition-ui',
        mono && 'font-mono text-[12px]',
        active
          ? tone === 'pos'
            ? 'bg-pos/15 text-pos ring-pos/30'
            : tone === 'neg'
              ? 'bg-neg/15 text-neg ring-neg/30'
              : 'bg-accent/15 text-accent ring-accent/30'
          : 'text-fg-muted ring-line hover:bg-surface-2 hover:text-fg'
      )}
    >
      {children}
    </button>
  );
}

function LevelPicker({ value, onChange }: { value: Level; onChange: (level: Level) => void }) {
  const t = useTranslations('journal');

  return (
    <div className="flex items-center gap-2">
      <span className="text-[11px] text-fg-subtle">{t('ratingLow')}</span>
      {([1, 2, 3, 4, 5] as Level[]).map((step) => (
        <button
          key={step}
          type="button"
          onClick={() => onChange(step)}
          aria-label={String(step)}
          aria-pressed={value === step}
          className={cn(
            'size-8 rounded-lg text-[13px] font-medium tabular-nums ring-1 ring-inset transition-ui',
            value === step
              ? 'bg-accent/15 text-accent ring-accent/30'
              : 'text-fg-muted ring-line hover:bg-surface-2 hover:text-fg'
          )}
        >
          {step}
        </button>
      ))}
      <span className="text-[11px] text-fg-subtle">{t('ratingHigh')}</span>
    </div>
  );
}
