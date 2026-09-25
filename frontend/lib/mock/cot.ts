import type {
  CotBoardView,
  CotCurrencyView,
  CotDetailView,
  CotPointView,
  CotWeekView,
} from '@/lib/data/types';

/**
 * Offline COT fixtures. Latest nets mirror the backend fixture table so the
 * two demo modes tell one story; history is a deterministic walk that ends
 * exactly on the latest value, the same convention `lib/mock/history.ts` uses.
 */

const LATEST: Record<string, number> = {
  USD: -12.4, EUR: 48.2, GBP: 31.5, JPY: 62.8,
  AUD: 3.1, CHF: -18.6, CAD: -22.4, NZD: -1.2,
  // Asset-level contracts, mirroring the backend fixture table.
  XAUUSD: 186.3, NASDAQ: -14.6, XAGUSD: 23.6, SPX: -15.7,
};

/** Matches the backend's scoring window: five years of weekly reports. */
const WEEKS = 261;

/** The board's sparkline shows only the last year of it. */
const BOARD_WEEKS = 52;

function mulberry32(seed: number) {
  return () => {
    seed |= 0;
    seed = (seed + 0x6d2b79f5) | 0;
    let t = Math.imul(seed ^ (seed >>> 15), 1 | seed);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

function seedFor(code: string): number {
  return code.split('').reduce((a, c) => a * 31 + c.charCodeAt(0), 11);
}

/** Most recent Tuesday, UTC — the report's as-of convention. */
function latestTuesday(): Date {
  const now = new Date();
  const day = new Date(Date.UTC(now.getUTCFullYear(), now.getUTCMonth(), now.getUTCDate()));
  const shift = (day.getUTCDay() - 2 + 7) % 7;
  day.setUTCDate(day.getUTCDate() - shift);
  return day;
}

function buildCurrency(code: string, latest: number): CotCurrencyView {
  const rand = mulberry32(seedFor(code));
  const end = latestTuesday();

  // Walk backwards from the known endpoint so the newest value is exact.
  const nets: number[] = [latest];
  let value = latest;
  for (let i = 1; i < WEEKS; i++) {
    value -= (rand() - 0.5) * Math.max(6, Math.abs(latest) * 0.35);
    nets.unshift(Math.round(value * 10) / 10);
  }

  const history = nets.map((net, i) => ({
    period: new Date(end.getTime() - (WEEKS - 1 - i) * 7 * 86_400_000)
      .toISOString()
      .slice(0, 10),
    net,
  }));

  const below = nets.filter((v) => v < latest).length;
  const percentile = Math.round((100 * below) / nets.length);

  return {
    currency: code,
    net: latest,
    weeklyChange: Math.round((latest - nets[nets.length - 2]) * 10) / 10,
    percentile,
    normalized:
      percentile >= 80 ? 2 : percentile >= 60 ? 1 : percentile >= 40 ? 0 : percentile >= 20 ? -1 : -2,
    isExtreme: percentile >= 90 || percentile <= 10,
    reportDate: history[history.length - 1].period,
    history,
  };
}

/**
 * Typical non-commercial open interest per market, in contracts. Only the
 * ORDER OF MAGNITUDE matters: it sets how big a net of, say, 48.2K is relative
 * to the crowd holding it, which is the one thing the legs add over the net.
 */
const GROSS: Record<string, number> = {
  USD: 60_000, EUR: 480_000, GBP: 190_000, JPY: 240_000,
  AUD: 160_000, CHF: 90_000, CAD: 190_000, NZD: 60_000,
  XAUUSD: 420_000, NASDAQ: 115_000, XAGUSD: 53_000, SPX: 560_000,
};

/**
 * Splits a net back into two legs.
 *
 * The legs must reconstruct the net exactly — long − short is the net in
 * contracts, always — because the table and the chart above it are read
 * together, and a fixture where they disagreed would teach the reader to
 * distrust a relationship that holds in the real data.
 */
function toWeeks(code: string, history: CotPointView[]): CotWeekView[] {
  const rand = mulberry32(seedFor(code) + 7);
  const gross = GROSS[code] ?? 100_000;

  const rows = history.map((point) => {
    const net = Math.round(point.net * 1000);

    // Gross participation drifts on its own, so the bars are not just a
    // mirrored copy of the net line.
    const total = Math.round(gross * (0.75 + rand() * 0.5));

    // Both legs must stay positive: |net| can exceed a small drawn total.
    const span = Math.max(total, Math.abs(net) + Math.round(gross * 0.15));
    const long = Math.round((span + net) / 2);

    return { reportDate: point.period, long, short: long - net, net };
  });

  return rows.map((row, i) => {
    const previous = i > 0 ? rows[i - 1] : null;
    const share = (part: number, of: number) => Math.round((10000 * part) / of) / 100;

    const longShare = share(row.long, row.long + row.short);
    const previousShare = previous
      ? share(previous.long, previous.long + previous.short)
      : null;

    return {
      ...row,
      longShare,
      shortShare: Math.round((100 - longShare) * 100) / 100,
      longChange: previous ? row.long - previous.long : null,
      shortChange: previous ? row.short - previous.short : null,
      longShareChange:
        previousShare === null ? null : Math.round((longShare - previousShare) * 100) / 100,
    };
  });
}

let cache: CotCurrencyView[] | null = null;

function all(): CotCurrencyView[] {
  cache ??= Object.entries(LATEST)
    .map(([code, net]) => buildCurrency(code, net))
    .sort((a, b) => b.percentile - a.percentile || a.currency.localeCompare(b.currency));
  return cache;
}

export function getCotBoard(): CotBoardView {
  const currencies = all().map((c) => ({
    ...c,
    history: c.history.slice(-BOARD_WEEKS),
  }));

  return { reportDate: currencies[0]?.reportDate ?? null, currencies };
}

export function getCotDetail(code: string): CotDetailView | null {
  const row = all().find((c) => c.currency === code.toUpperCase());
  if (!row) return null;

  const high = row.history.reduce((a, b) => (b.net > a.net ? b : a));
  const low = row.history.reduce((a, b) => (b.net < a.net ? b : a));

  return {
    code: row.currency,
    net: row.net,
    weeklyChange: row.weeklyChange,
    percentile: row.percentile,
    normalized: row.normalized,
    isExtreme: row.isExtreme,
    reportDate: row.reportDate,
    windowHigh: high,
    windowLow: low,
    history: row.history,
    weeks: toWeeks(row.currency, row.history),
  };
}
