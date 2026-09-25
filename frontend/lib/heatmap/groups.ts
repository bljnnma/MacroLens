import type { FactorCategory } from '@/lib/mock/types';

/**
 * Column grouping for the heatmap.
 *
 * Mirrors `HeatmapGroups` on the API, which is the authority: the real path
 * receives factors already sorted. This exists so the OFFLINE path satisfies
 * the same contract — a fixture that returned factors in catalogue order would
 * render a category's header twice, split around a column from another group,
 * and only in demo mode.
 */

/**
 * Reads outside-in: what price and speculators are doing now, then the releases
 * that explain it, then policy — where the macro story lands rather than where
 * it starts.
 */
export const GROUP_ORDER: FactorCategory[] = [
  'technical',
  'positioning',
  'growth',
  'inflation',
  'labour',
  'policy',
  'sentiment',
];

/** An unlisted category sorts last rather than disappearing. */
export function groupRank(category: FactorCategory): number {
  const index = GROUP_ORDER.indexOf(category);
  return index < 0 ? GROUP_ORDER.length : index;
}

/**
 * Groups first, `displayOrder` inside a group — the catalogue order is
 * overridden for grouping, not discarded.
 */
export function arrangeFactors<T extends { category: FactorCategory; displayOrder: number }>(
  factors: readonly T[]
): T[] {
  return [...factors].sort(
    (a, b) => groupRank(a.category) - groupRank(b.category) || a.displayOrder - b.displayOrder
  );
}

export interface FactorGroup {
  category: FactorCategory;
  /** Columns the header spans. */
  span: number;
  /** Code of the group's first column, so the body can draw the divider. */
  firstCode: string;
}

/**
 * Contiguous runs, taken from the order as given rather than re-sorted: if a
 * source ever breaks contiguity the header shows it plainly instead of hiding
 * it behind a second sort.
 */
export function factorGroups<T extends { category: FactorCategory; code: string }>(
  factors: readonly T[]
): FactorGroup[] {
  const groups: FactorGroup[] = [];

  for (const factor of factors) {
    const last = groups.at(-1);
    if (last && last.category === factor.category) last.span++;
    else groups.push({ category: factor.category, span: 1, firstCode: factor.code });
  }

  return groups;
}
