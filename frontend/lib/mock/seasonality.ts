import type {
  SeasonalMonthView,
  SeasonalityListView,
  SeasonalityView,
} from '@/lib/data/types';
import { isReliable } from '@/lib/seasonality/rules';

/**
 * Offline seasonality fixtures.
 *
 * Deliberately built to reproduce the finding rather than a tidy pattern: most
 * months sit inside the noise, the ten-year and full-history windows disagree
 * where the sample is thin, and almost nothing clears the reliability bar. A
 * fixture that showed twelve clean seasonal patterns would teach the reader
 * the opposite of what the real data says.
 */

const SPEC: Record<string, { years: number; source: string }> = {
  DXY: { years: 21, source: 'DTWEXBGS · Fred' },
  NASDAQ: { years: 30, source: 'NASDAQ100 · Fred' },
  USDCAD: { years: 27, source: 'M.CAD.EUR.SP00.A,M.USD.EUR.SP00.A · Ecb' },
  USDCHF: { years: 27, source: 'M.CHF.EUR.SP00.A,M.USD.EUR.SP00.A · Ecb' },
  EURUSD: { years: 27, source: 'M.USD.EUR.SP00.A · Ecb' },
  GBPUSD: { years: 27, source: 'M.USD.EUR.SP00.A,M.GBP.EUR.SP00.A · Ecb' },
  USDJPY: { years: 27, source: 'M.JPY.EUR.SP00.A,M.USD.EUR.SP00.A · Ecb' },
  AUDUSD: { years: 27, source: 'M.USD.EUR.SP00.A,M.AUD.EUR.SP00.A · Ecb' },
  NZDUSD: { years: 27, source: 'M.USD.EUR.SP00.A,M.NZD.EUR.SP00.A · Ecb' },
  XAUUSD: { years: 22, source: 'monthly:GLD · AlphaVantage' },
  XAGUSD: { years: 20, source: 'monthly:SLV · AlphaVantage' },
  SPX: { years: 26, source: 'monthly:SPY · AlphaVantage' },
};

const YEAR = new Date().getUTCFullYear();
const MONTH = new Date().getUTCMonth() + 1;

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
  return code.split('').reduce((a, c) => a * 31 + c.charCodeAt(0), 17);
}

function round(value: number, digits = 2): number {
  const f = 10 ** digits;
  return Math.round(value * f) / f;
}

function buildMonths(symbol: string, years: number): SeasonalMonthView[] {
  const rand = mulberry32(seedFor(symbol));
  const months: SeasonalMonthView[] = [];

  for (let month = 1; month <= 12; month++) {
    // Monthly returns are dominated by noise; the seasonal component is a small
    // drift on top. That ratio is the whole point of the screen.
    const drift = (rand() - 0.5) * 1.6;
    const sd = 2.6 + rand() * 2.4;

    const returns: number[] = [];
    for (let i = 0; i < years - 1; i++) {
      returns.push(drift + (rand() - 0.5) * sd * 3.2);
    }

    const recent = returns.slice(-10);
    const positive = (a: number[]) => a.filter((v) => v > 0).length;
    const mean = (a: number[]) => a.reduce((s, v) => s + v, 0) / a.length;
    const m = mean(returns);

    months.push({
      month,
      allAverage: round(m),
      allPositive: positive(returns),
      allCount: returns.length,
      recentAverage: returns.length >= 8 ? round(mean(recent)) : null,
      recentPositive: returns.length >= 8 ? positive(recent) : null,
      recentCount: returns.length >= 8 ? recent.length : null,
      allStdDev: round(
        Math.sqrt(returns.reduce((s, v) => s + (v - m) ** 2, 0) / returns.length)
      ),
      thisYear: month < MONTH ? round(drift + (rand() - 0.5) * sd * 4) : null,
    });
  }

  return months;
}

let cache: Map<string, SeasonalityView> | null = null;

function all(): Map<string, SeasonalityView> {
  if (!cache) {
    cache = new Map();
    for (const [symbol, spec] of Object.entries(SPEC)) {
      cache.set(symbol, {
        symbol,
        year: YEAR,
        sampleMonths: spec.years * 12 - 1,
        firstYear: YEAR - spec.years,
        source: spec.source,
        months: buildMonths(symbol, spec.years),
      });
    }
  }
  return cache;
}

export function getSeasonalityBoard(): SeasonalityListView {
  const assets = [...all().values()]
    .map((a) => ({
      symbol: a.symbol,
      sampleMonths: a.sampleMonths,
      reliableMonths: a.months.filter(isReliable).length,
    }))
    .sort((a, b) => b.reliableMonths - a.reliableMonths || a.symbol.localeCompare(b.symbol));

  return { assets };
}

export function getSeasonalityDetail(symbol: string): SeasonalityView | null {
  return all().get(symbol.toUpperCase()) ?? null;
}
