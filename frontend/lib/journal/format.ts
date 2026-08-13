import type { Locale } from '@/lib/mock/types';

/**
 * Money and duration, kept out of `lib/format.ts` because that file formats
 * scores and macro readings — dimensionless things. An account balance has a
 * currency and a sign convention, and mixing the two vocabularies is how a
 * P/L ends up rendered as a normalized score.
 */

export function formatMoney(value: number, locale: Locale, currency = 'USD'): string {
  const formatted = new Intl.NumberFormat(locale === 'mn' ? 'mn-MN' : 'en-US', {
    style: 'currency',
    currency,
    maximumFractionDigits: 2,
    minimumFractionDigits: 2,
  }).format(Math.abs(value));

  // The sign leads. A trader scanning a column reads the first character, and
  // a minus buried inside a currency format is easy to miss.
  if (value > 0) return `+${formatted}`;
  if (value < 0) return `-${formatted}`;
  return formatted;
}

export function formatRiskPercent(risk: number | null): string {
  if (risk === null) return '——';
  return `${(risk * 100).toFixed(risk * 100 >= 10 ? 0 : 2).replace(/\.?0+$/, '')}%`;
}

export function formatDuration(fromIso: string, toIso: string, locale: Locale): string {
  const minutes = Math.max(
    0,
    Math.round((new Date(toIso).getTime() - new Date(fromIso).getTime()) / 60_000)
  );

  if (minutes < 60) return locale === 'mn' ? `${minutes}м` : `${minutes}m`;

  const hours = Math.floor(minutes / 60);
  const rest = minutes % 60;
  const h = locale === 'mn' ? 'ц' : 'h';
  const m = locale === 'mn' ? 'м' : 'm';

  return rest === 0 ? `${hours}${h}` : `${hours}${h} ${rest}${m}`;
}

export function formatPrice(value: number, digits: number): string {
  return value.toFixed(digits);
}

/** Digits implied by the quote itself, so JPY pairs do not render five decimals. */
export function priceDigits(price: number): number {
  return price >= 100 ? 2 : price >= 10 ? 3 : 5;
}
