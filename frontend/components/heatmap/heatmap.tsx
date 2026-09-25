'use client';

import { useMemo, useState } from 'react';
import { useTranslations } from 'next-intl';
import { useRouter } from '@/i18n/routing';
import { cn } from '@/lib/utils';
import { heatmapCellClass, TIER_TEXT, tierFromScore } from '@/lib/score';
import { factorGroups } from '@/lib/heatmap/groups';
import { formatNormalized, formatSigned, formatScore } from '@/lib/format';
import type { Bias, FactorCategory, NormalizedScore } from '@/lib/mock/types';

export interface HeatmapFactorView {
  code: string;
  label: string;
  name: string;
  category: FactorCategory;
}

export interface HeatmapCellView {
  factorCode: string;
  n: NormalizedScore | null;
  rawLabel: string;
  weight: number;
  contribution: number;
  inProfile: boolean;
}

export interface HeatmapRowView {
  symbol: string;
  name: string;
  score: number;
  bias: Bias;
  cells: HeatmapCellView[];
}

// Toned by the five-step tier, not the stored three-step bias: a 37.7 next to
// a 50.4 should not share a colour.

export function Heatmap({
  factors,
  rows,
  showScoreColumn = true,
  compact = false,
}: {
  factors: HeatmapFactorView[];
  rows: HeatmapRowView[];
  showScoreColumn?: boolean;
  compact?: boolean;
}) {
  const t = useTranslations();
  const router = useRouter();
  // Reading a matrix cell means answering "which row, which column" at once.
  // At 10x9 the eye loses its place constantly; the crosshair is what fixes it.
  const [hover, setHover] = useState<{ row: string; col: string } | null>(null);

  const cellW = compact ? 'min-w-[64px]' : 'min-w-[84px]';
  const cellH = compact ? 'h-10' : 'h-12';

  // Ten bare factor codes in a row do not say which are macro releases and
  // which are price-derived, so a reader has to already know the model to read
  // the matrix. The grouped header carries that structure in the layout.
  const groups = useMemo(() => factorGroups(factors), [factors]);

  // Group boundaries continue down through the body — a header rule that stops
  // at the header only separates the labels, not the data under them.
  const groupStarts = useMemo(
    () => new Set(groups.map((g) => g.firstCode)),
    [groups]
  );

  const hoveredCategory = factors.find((f) => f.code === hover?.col)?.category;

  // The asset cell's background rides the score on a continuous green↔red
  // ramp: distance from 50 sets how far the surface is mixed toward the same
  // candle hues the cells use, so a scan down the left edge reads the whole
  // board before a single number is read. Capped at 55% — beyond that the
  // muted asset NAME under the symbol starts losing contrast — and mixed from
  // an OPAQUE base because a sticky cell with a translucent background lets
  // the scrolling matrix ghost through underneath it.
  const assetCellStyle = (score: number, hovered: boolean): React.CSSProperties => {
    const base = hovered ? 'var(--surface-2)' : 'var(--surface)';
    const strength = Math.min(1, Math.abs(score - 50) / 25) * 55;
    if (strength < 2) return { backgroundColor: base };
    const hue = score > 50 ? 'var(--cell-p2)' : 'var(--cell-n2)';
    return { backgroundColor: `color-mix(in oklab, ${hue} ${strength.toFixed(0)}%, ${base})` };
  };

  return (
    <div className="overflow-hidden rounded-[12px] border border-line bg-surface">
      <div className="overflow-x-auto">
        <table className="w-full border-separate border-spacing-0 text-left">
          <thead>
            <tr>
              {/* The asset width is FIXED, not min: the score column pins at
                  left-[140px], and a sticky offset only holds if the column in
                  front of it cannot stretch. */}
              <th
                rowSpan={2}
                className={cn(
                  'sticky left-0 z-20 w-[140px] min-w-[140px] max-w-[140px] border-b border-r border-line bg-surface px-4 py-2.5',
                  'align-middle text-[11px] font-medium uppercase tracking-wider text-fg-subtle'
                )}
              >
                {t('common.asset')}
              </th>
              {/* Score sits BESIDE the asset, both pinned left, so the one
                  number that summarises a row never scrolls away while the
                  factor columns do. The strong rule now falls after the score —
                  it separates the pinned pair from the scrolling matrix. */}
              {showScoreColumn && (
                <th
                  rowSpan={2}
                  className="sticky left-[140px] z-20 min-w-[72px] border-b border-r border-line-strong bg-surface px-3 py-2.5 text-center align-middle text-[11px] font-medium uppercase tracking-wider text-fg-subtle"
                >
                  {t('common.score')}
                </th>
              )}
              {groups.map((g, i) => (
                <th
                  key={g.category}
                  colSpan={g.span}
                  scope="colgroup"
                  // Short label, full name on hover. The full names widened
                  // single-column groups by 60% ("Хөдөлмөрийн зах зээл" over one
                  // 84px column), and a heatmap whose columns are different
                  // widths stops reading as a matrix.
                  title={t(`category.${g.category}`)}
                  className={cn(
                    'border-b border-line bg-surface-2/60 py-1.5 text-center transition-ui',
                    // A group label is the widest text in its column, so its
                    // own padding and tracking set the column width. The
                    // compact grid gets less of both rather than a stretched
                    // column.
                    compact ? 'px-1' : 'px-2',
                    i > 0 && 'border-l border-l-line-strong',
                    hoveredCategory === g.category && 'bg-surface-2'
                  )}
                >
                  <span
                    className={cn(
                      'font-semibold uppercase text-fg-muted',
                      compact ? 'text-[9px] tracking-normal' : 'text-[10px] tracking-wide'
                    )}
                  >
                    {t(`categoryShort.${g.category}`)}
                  </span>
                </th>
              ))}
            </tr>
            <tr>
              {factors.map((f) => (
                <th
                  key={f.code}
                  title={f.name}
                  className={cn(
                    'border-b border-line bg-surface px-2 py-2.5 text-center transition-ui',
                    cellW,
                    groupStarts.has(f.code) && 'border-l border-l-line-strong',
                    hover?.col === f.code && 'bg-surface-2'
                  )}
                >
                  <span className="font-mono text-[11px] font-medium uppercase tracking-wide text-fg-subtle">
                    {f.code}
                  </span>
                </th>
              ))}
            </tr>
          </thead>
          <tbody>
            {rows.map((row) => (
              <tr key={row.symbol}>
                <th
                  scope="row"
                  style={assetCellStyle(row.score, hover?.row === row.symbol)}
                  className={cn(
                    'sticky left-0 z-10 w-[140px] min-w-[140px] max-w-[140px] border-b border-r border-line px-4 text-left transition-ui',
                    cellH
                  )}
                  onMouseEnter={() => setHover({ row: row.symbol, col: '' })}
                >
                  {/* py-1.5 is a touch-target fix, not spacing: with the name
                      hidden in compact mode this button measured 20px tall on a
                      phone, and a 20px target next to nine more of them is a
                      mis-tap machine. */}
                  <button
                    type="button"
                    onClick={() => router.push(`/assets/${row.symbol.toLowerCase()}`)}
                    className="flex flex-col items-start gap-0.5 py-1.5 text-left"
                  >
                    <span className="font-mono text-[13px] font-medium text-fg hover:text-accent">
                      {row.symbol}
                    </span>
                    {!compact && (
                      <span className="max-w-[120px] truncate text-[11px] text-fg-muted">
                        {row.name}
                      </span>
                    )}
                  </button>
                </th>

                {showScoreColumn && (
                  <td
                    className={cn(
                      'sticky left-[140px] z-10 border-b border-r border-line-strong bg-surface px-3 text-center transition-ui',
                      hover?.row === row.symbol && 'bg-surface-2'
                    )}
                  >
                    <span
                      data-numeric
                      className={cn(
                        'text-[14px] font-semibold tabular-nums',
                        TIER_TEXT[tierFromScore(row.score)]
                      )}
                    >
                      {formatScore(row.score)}
                    </span>
                  </td>
                )}

                {factors.map((f) => {
                  const cell = row.cells.find((c) => c.factorCode === f.code);
                  const n = cell?.n ?? null;
                  const active = hover?.row === row.symbol || hover?.col === f.code;
                  const outOfProfile = cell ? !cell.inProfile : true;

                  // Three distinct states, three distinct glyphs:
                  //   +2/-1/0  scored
                  //   ·        not modelled by this market's profile
                  //   ——       modelled, but data missing or stale
                  const glyph = outOfProfile ? '·' : formatNormalized(n);
                  const title = outOfProfile
                    ? `${f.name} — ${t('heatmap.notInProfile')}`
                    : n === null
                      ? `${f.name} — ${t('heatmap.unavailable')}`
                      : `${f.name} · ${row.symbol}\n${cell?.rawLabel ?? ''}\n${t('common.normalizedScore')} ${formatNormalized(n)} · ${t('common.weight')} ${cell?.weight ?? 0} · ${t('common.contribution')} ${formatSigned(cell?.contribution ?? 0)}`;

                  return (
                    <td
                      key={f.code}
                      className={cn(
                        'border-b border-line p-1',
                        cellW,
                        groupStarts.has(f.code) && 'border-l border-l-line-strong'
                      )}
                      onMouseEnter={() => setHover({ row: row.symbol, col: f.code })}
                      onMouseLeave={() => setHover(null)}
                    >
                      <button
                        type="button"
                        onClick={() =>
                          router.push(`/assets/${row.symbol.toLowerCase()}#factor-${f.code}`)
                        }
                        title={title}
                        className={cn(
                          'flex w-full items-center justify-center rounded-[4px] text-[13px] font-semibold tabular-nums transition-ui',
                          compact ? 'h-8' : 'h-10',
                          outOfProfile
                            ? 'bg-transparent text-fg-subtle/40'
                            : heatmapCellClass(n),
                          // fg-based, not white: a white ring vanishes on a
                          // light-theme cell.
                          active && 'ring-1 ring-inset ring-fg/25',
                          (n === null || outOfProfile) && 'font-normal'
                        )}
                        data-numeric
                      >
                        {glyph}
                      </button>
                    </td>
                  );
                })}

              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  );
}

export function HeatmapLegend() {
  const t = useTranslations();
  const steps: NormalizedScore[] = [-2, -1, 0, 1, 2];

  return (
    <div className="flex flex-wrap items-center gap-4 px-1 pt-4 text-[12px] text-fg-subtle">
      <span className="uppercase tracking-wider">{t('heatmap.legend')}</span>
      <span className="flex items-center gap-1.5">
        <span>{t('heatmap.strongNegative')}</span>
        {steps.map((s) => (
          <span
            key={s}
            data-numeric
            className={cn(
              'flex size-6 items-center justify-center rounded-[4px] text-[11px] font-semibold tabular-nums',
              heatmapCellClass(s)
            )}
          >
            {formatNormalized(s)}
          </span>
        ))}
        <span>{t('heatmap.strongPositive')}</span>
      </span>
      <span className="flex items-center gap-1.5">
        <span className="flex size-6 items-center justify-center rounded-[4px] bg-surface text-[11px] text-fg-subtle">
          ——
        </span>
        {t('heatmap.unavailable')}
      </span>
      <span className="flex items-center gap-1.5">
        <span className="flex size-6 items-center justify-center rounded-[4px] text-[11px] text-fg-subtle/40">
          ·
        </span>
        {t('heatmap.notInProfile')}
      </span>
    </div>
  );
}
