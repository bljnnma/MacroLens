import type { Locale } from '@/lib/mock/types';

export const UB_TIMEZONE = 'Asia/Ulaanbaatar';

/** Scores carry one decimal so `50 + Σcontributions` closes exactly on screen. */
export function formatScore(score: number): string {
  return score.toFixed(1);
}

export function formatSigned(value: number, digits = 1): string {
  const fixed = value.toFixed(digits);
  return value > 0 ? `+${fixed}` : fixed;
}

/**
 * Whole steps print bare, half steps print one decimal: +1, +1.5, -2.
 *
 * Not a fixed one decimal for everything — "+1.0" in every cell reads as
 * spurious precision, and most cells are whole. The decimal appears exactly
 * where it carries information.
 */
export function formatNormalized(n: number | null): string {
  if (n === null) return '——';
  if (n === 0) return '0';

  const text = Number.isInteger(n) ? String(Math.abs(n)) : Math.abs(n).toFixed(1);
  return n > 0 ? `+${text}` : `-${text}`;
}

export function formatPercent(value: number, digits = 0): string {
  return `${(value * 100).toFixed(digits)}%`;
}

const RELATIVE_UNITS: [Intl.RelativeTimeFormatUnit, number][] = [
  ['second', 60],
  ['minute', 60],
  ['hour', 24],
  ['day', 7],
];

/**
 * Relative rather than absolute: across a 12-hour offset, an absolute
 * "last updated" timestamp reliably confuses people about data freshness.
 */
export function formatRelativeTime(iso: string, now: Date, locale: Locale): string {
  const diffSeconds = Math.round((new Date(iso).getTime() - now.getTime()) / 1000);
  const rtf = new Intl.RelativeTimeFormat(locale === 'mn' ? 'mn' : 'en', {
    numeric: 'auto',
    style: 'narrow',
  });

  let value = diffSeconds;
  for (const [unit, step] of RELATIVE_UNITS) {
    if (Math.abs(value) < step) return rtf.format(value, unit);
    value = Math.round(value / step);
  }
  return rtf.format(value, 'week');
}

export function formatTimeInZone(
  iso: string,
  locale: Locale,
  timeZone: string = UB_TIMEZONE
): string {
  return new Intl.DateTimeFormat(locale === 'mn' ? 'mn-MN' : 'en-GB', {
    hour: '2-digit',
    minute: '2-digit',
    hour12: false,
    timeZone,
  }).format(new Date(iso));
}

export function formatDateInZone(
  iso: string,
  locale: Locale,
  timeZone: string = UB_TIMEZONE
): string {
  return new Intl.DateTimeFormat(locale === 'mn' ? 'mn-MN' : 'en-GB', {
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
    timeZone,
  }).format(new Date(iso));
}

const EN_MONTHS = [
  'Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun',
  'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec',
];

export type DatePrecision = 'day' | 'month' | 'full';

/**
 * Compact date labels for charts and dense tables, built WITHOUT locale data.
 *
 * Two bugs live in the obvious `Intl.DateTimeFormat(..., { month: 'short' })`
 * here, and both were real:
 *
 * 1. A textual month under `mn-MN` depends on which ICU build is running.
 *    Node returns "2026 оны 8-р сарын 4"; a Chrome without the Mongolian
 *    locale falls back to "Aug 4, 2026". In a client component that is a
 *    hydration mismatch on every row, and in the browser it is simply the
 *    wrong language.
 * 2. `new Date("2026-08-04")` is UTC midnight, and Intl then renders it in the
 *    viewer's zone — west of Greenwich the label reads 3 August. These are
 *    date-only values with no instant attached, so the string is split
 *    directly instead.
 *
 * Mongolian stays numeric because its month names are inflected ("8-р сарын"),
 * and it matches the convention `formatDateInZone` already sets.
 */
export function formatAxisDate(iso: string, locale: Locale, precision: DatePrecision): string {
  const [year, month, day] = iso.slice(0, 10).split('-');

  if (locale === 'mn') {
    if (precision === 'day') return `${month}.${day}`;
    if (precision === 'month') return `${year}.${month}`;
    return `${year}.${month}.${day}`;
  }

  const name = EN_MONTHS[Number(month) - 1] ?? month;
  if (precision === 'day') return `${Number(day)} ${name}`;
  if (precision === 'month') return `${name} ${year.slice(2)}`;
  return `${Number(day)} ${name} ${year}`;
}

export function formatWeekday(iso: string, locale: Locale, timeZone = UB_TIMEZONE): string {
  return new Intl.DateTimeFormat(locale === 'mn' ? 'mn-MN' : 'en-GB', {
    weekday: 'long',
    timeZone,
  }).format(new Date(iso));
}

export function dayKeyInZone(iso: string, timeZone = UB_TIMEZONE): string {
  return new Intl.DateTimeFormat('en-CA', {
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
    timeZone,
  }).format(new Date(iso));
}

export function formatIndicatorValue(value: number | null, unit: string): string {
  if (value === null) return '—';
  if (unit === '%' || unit === 'pp') return `${value.toFixed(1)}%`;
  if (unit === 'K') return `${value > 0 ? '+' : ''}${value.toFixed(0)}K`;
  return value.toFixed(1);
}

export function countdown(iso: string, now: Date): { hours: number; minutes: number } | null {
  const diff = new Date(iso).getTime() - now.getTime();
  if (diff <= 0) return null;
  return {
    hours: Math.floor(diff / 3_600_000),
    minutes: Math.floor((diff % 3_600_000) / 60_000),
  };
}

/**
 * Decimals for an instrument price, from its magnitude alone.
 *
 * One rule in one place because there were three and they disagreed: the trend
 * board used `>=1000 ? 0 : >=100 ? 2 : 4`, the backend's TREND label used
 * `>=100 ? 0 : 4` while its comment claimed the two matched, and neither had a
 * band for an instrument priced in tens. Adding silver (an ETF near $62) made
 * that gap visible as "62.7200", and USDJPY had been quietly printing "152"
 * with the pip rounded away the whole time.
 *
 *   >= 1000  index levels           29722
 *   >= 10    metals, JPY crosses    404.92 · 152.40 · 62.72
 *   < 10     everything else        1.0865
 */
export function priceDecimals(price: number): number {
  const size = Math.abs(price);
  if (size >= 1000) return 0;
  if (size >= 10) return 2;
  return 4;
}
