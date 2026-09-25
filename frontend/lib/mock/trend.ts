import type { TrendAssetView, TrendBoardView, TrendDetailView, TrendPointView } from '@/lib/data/types';

/**
 * Offline trend fixtures: a deterministic walk per symbol ending exactly on
 * the backend fixture's stated close, with the SMAs computed by the same
 * rolling-window arithmetic the API applies.
 */

const LATEST: Record<string, number> = {
  EURUSD: 1.0865, GBPUSD: 1.2712, USDJPY: 152.4, AUDUSD: 0.6588,
  NZDUSD: 0.5879, USDCAD: 1.3684, USDCHF: 0.8081, NASDAQ: 29722,
  // GLD, not spot: the offline fixture mirrors the real provenance, including
  // the fact that gold's closes come from an ETF an order of magnitude below
  // spot. A fixture that quietly used spot would hide the very thing the
  // source label exists to disclose.
  XAUUSD: 404.92,
  // SLV, same reasoning as GLD: a physically backed trust priced far below the
  // metal it holds.
  XAGUSD: 62.72,
  SPX: 5180,
};

const SOURCE: Record<string, string> = {
  EURUSD: 'D.USD.EUR.SP00.A · ecb',
  GBPUSD: 'D.USD.EUR.SP00.A,D.GBP.EUR.SP00.A · ecb',
  USDJPY: 'D.JPY.EUR.SP00.A,D.USD.EUR.SP00.A · ecb',
  AUDUSD: 'D.USD.EUR.SP00.A,D.AUD.EUR.SP00.A · ecb',
  NZDUSD: 'D.USD.EUR.SP00.A,D.NZD.EUR.SP00.A · ecb',
  USDCAD: 'D.CAD.EUR.SP00.A,D.USD.EUR.SP00.A · ecb',
  USDCHF: 'D.CHF.EUR.SP00.A,D.USD.EUR.SP00.A · ecb',
  NASDAQ: 'NASDAQ100 · fred',
  XAUUSD: 'GLD · alphaVantage',
  XAGUSD: 'SLV · alphaVantage',
  SPX: 'SP500 · fred',
};

const DAYS = 261;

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
  return code.split('').reduce((a, c) => a * 31 + c.charCodeAt(0), 13);
}

function latestWeekday(): Date {
  const now = new Date();
  const day = new Date(Date.UTC(now.getUTCFullYear(), now.getUTCMonth(), now.getUTCDate()));
  while (day.getUTCDay() === 0 || day.getUTCDay() === 6) day.setUTCDate(day.getUTCDate() - 1);
  return day;
}

function sma(closes: number[], index: number, length: number): number | null {
  if (index + 1 < length) return null;
  let sum = 0;
  for (let i = index - length + 1; i <= index; i++) sum += closes[i];
  return sum / length;
}

function buildAsset(symbol: string, latest: number): TrendAssetView {
  const rand = mulberry32(seedFor(symbol));
  const end = latestWeekday();

  const closes: number[] = [latest];
  let value = latest;
  for (let i = 1; i < DAYS; i++) {
    value *= 1 - (rand() - 0.5) * 0.012;
    closes.unshift(value);
  }

  const history: TrendPointView[] = closes.map((close, i) => ({
    date: new Date(end.getTime() - (DAYS - 1 - i) * 86_400_000).toISOString().slice(0, 10),
    close,
    sma3: sma(closes, i, 3),
    sma14: sma(closes, i, 14),
  }));

  const last = history[history.length - 1];
  const priorSma14 = sma(closes, closes.length - 2, 14)!;
  const cross = last.sma3! > last.sma14! ? 2 : last.sma3! < last.sma14! ? -2 : 0;
  const slope = last.sma14! > priorSma14 ? 1 : -1;
  const score =
    cross > 0 ? (slope < 0 ? 1 : 2) : cross < 0 ? (slope > 0 ? -1 : -2) : slope;

  return {
    symbol,
    close: latest,
    asOf: last.date,
    score,
    sma3: last.sma3!,
    sma14: last.sma14!,
    source: SOURCE[symbol] ?? null,
    history,
  };
}

let cache: TrendAssetView[] | null = null;

function all(): TrendAssetView[] {
  cache ??= Object.entries(LATEST)
    .map(([symbol, close]) => buildAsset(symbol, close))
    .sort(
      (a, b) =>
        Math.abs(b.score ?? 0) - Math.abs(a.score ?? 0) ||
        (b.score ?? 0) - (a.score ?? 0) ||
        a.symbol.localeCompare(b.symbol)
    );
  return cache;
}

export function getTrendBoard(): TrendBoardView {
  const assets = all().map((a) => ({ ...a, history: a.history.slice(-60) }));
  return { asOf: assets[0]?.asOf ?? null, assets };
}

export function getTrendDetail(symbol: string): TrendDetailView | null {
  const row = all().find((a) => a.symbol === symbol.toUpperCase());
  if (!row) return null;

  const prior = row.history[row.history.length - 2];

  return {
    symbol: row.symbol,
    close: row.close,
    dailyChange: prior ? row.close - prior.close : null,
    asOf: row.asOf,
    score: row.score,
    sma3: row.sma3,
    sma14: row.sma14,
    source: row.source,
    history: row.history,
  };
}
