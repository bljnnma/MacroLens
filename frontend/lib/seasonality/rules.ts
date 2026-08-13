import type { SeasonalMonthView } from '@/lib/data/types';

/**
 * Mirrors the backend's SeasonalityMath.IsReliable.
 *
 * Duplicated rather than served from the API because it decides how a cell is
 * PAINTED, and the paint has to stay consistent whether the page is running on
 * the live API or on fixtures. The two constants are pinned here so a change on
 * either side is a visible edit rather than a silent divergence.
 */
export const RELIABLE_HIT_RATE = 0.7;
export const MINIMUM_YEARS = 8;

export function isReliable(month: SeasonalMonthView): boolean {
  if (month.allCount < MINIMUM_YEARS) return false;

  // Direction, not sign of the mean: a month that fell in 8 of 10 years is a
  // pattern even when one outlier drags its average positive.
  const agreeing = Math.max(month.allPositive, month.allCount - month.allPositive);
  return agreeing >= RELIABLE_HIT_RATE * month.allCount;
}
