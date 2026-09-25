import { ApiError, apiGet } from './client';
import type {
  AssetDetailView,
  CalendarEventView,
  CotBoardView,
  CotDetailView,
  SeasonalityListView,
  SeasonalityView,
  TrendBoardView,
  TrendDetailView,
  HeatmapView,
  IndicatorView,
  MarketSnapshotView,
  MetaView,
  ScoreHistoryView,
  SetupSort,
  TopSetupView,
} from './types';
import type { Market } from '@/lib/mock/types';

/** Presentation-only, so it stays on the client rather than bloating the API. */
const FLAG: Record<string, string> = {
  USD: '🇺🇸', EUR: '🇪🇺', GBP: '🇬🇧', JPY: '🇯🇵',
  AUD: '🇦🇺', CHF: '🇨🇭', CAD: '🇨🇦', NZD: '🇳🇿',
};

const ORIGIN_TZ: Record<string, string> = {
  USD: 'America/New_York', EUR: 'Europe/Frankfurt', GBP: 'Europe/London', JPY: 'Asia/Tokyo',
  AUD: 'Australia/Sydney', CHF: 'Europe/Zurich', CAD: 'America/Toronto', NZD: 'Pacific/Auckland',
};

/** Maps the API's IndicatorUnit onto the token `formatIndicatorValue` expects. */
const UNIT: Record<string, string> = {
  percent: '%',
  percentagePoints: 'pp',
  thousands: 'K',
  // Same suffix, different sign convention on the API side: a count is never
  // printed with a leading plus. Both land on 'K' here because the frontend
  // token only selects a suffix.
  thousandsCount: 'K',
  index: 'index',
  absolute: '',
};

export async function apiTopSetups(
  locale: string,
  limit = 8,
  market?: Market,
  sort?: SetupSort
) {
  return apiGet<TopSetupView[]>('/api/v1/top-setups', {
    locale,
    query: { limit, market, sort },
  });
}

export async function apiRankedAssets(locale: string) {
  // Its own endpoint, not the heatmap projection: Markets must show real
  // coverage, including for assets below the sufficiency floor.
  return apiGet<TopSetupView[]>('/api/v1/assets', { locale });
}

export async function apiMeta(locale: string) {
  return apiGet<MetaView>('/api/v1/meta', { locale, revalidate: 30 });
}

export async function apiCotDetail(locale: string, code: string) {
  try {
    const detail = await apiGet<CotDetailView>(`/api/v1/cot/${encodeURIComponent(code)}`, {
      locale,
      revalidate: 300,
    });

    // Defaulted here, not at the call site: the five-minute fetch cache can
    // still be serving a body that predates this field, and that body is shared
    // across every reader. `weeks.map` on undefined would take the page down
    // for the remainder of the window.
    return { ...detail, weeks: detail.weeks ?? [] };
  } catch (error) {
    if (error instanceof ApiError && error.status === 404) return null;
    throw error;
  }
}

export async function apiSeasonality(locale: string) {
  // Monthly data: a day of caching is still finer than the data changes.
  return apiGet<SeasonalityListView>('/api/v1/seasonality', { locale, revalidate: 21600 });
}

export async function apiSeasonalityDetail(locale: string, symbol: string) {
  try {
    return await apiGet<SeasonalityView>(`/api/v1/seasonality/${encodeURIComponent(symbol)}`, {
      locale,
      revalidate: 21600,
    });
  } catch (error) {
    if (error instanceof ApiError && error.status === 404) return null;
    throw error;
  }
}

export async function apiTrend(locale: string) {
  // Daily closes: an hour bounds how fast a fresh ECB print appears.
  return apiGet<TrendBoardView>('/api/v1/trend', { locale, revalidate: 3600 });
}

export async function apiTrendDetail(locale: string, symbol: string) {
  try {
    return await apiGet<TrendDetailView>(`/api/v1/trend/${encodeURIComponent(symbol)}`, {
      locale,
      revalidate: 3600,
    });
  } catch (error) {
    if (error instanceof ApiError && error.status === 404) return null;
    throw error;
  }
}

export async function apiCot(locale: string) {
  // The report is weekly; five minutes only bounds how long a Friday release
  // takes to appear, without hammering the API on every page view.
  return apiGet<CotBoardView>('/api/v1/cot', { locale, revalidate: 300 });
}

export async function apiHeatmap(locale: string, limit?: number, market?: Market) {
  return apiGet<HeatmapView>('/api/v1/heatmap', { locale, query: { limit, market } });
}

export async function apiAsset(locale: string, symbol: string) {
  try {
    const asset = await apiGet<AssetDetailView>(`/api/v1/assets/${symbol.toUpperCase()}`, {
      locale,
    });

    // Responses are cached for `revalidate` seconds, so a cached body can predate
    // a field the current types declare as required — which is exactly how adding
    // `readings` turned the asset page into a 500 for every symbol whose response
    // was already warm. The type is a compile-time claim about the CURRENT API;
    // only the boundary can make it true at runtime.
    return {
      ...asset,
      factors: asset.factors.map((f) => ({ ...f, readings: f.readings ?? [] })),
    };
  } catch {
    return null;
  }
}

export async function apiAssetHistory(locale: string, symbol: string, days = 30) {
  return apiGet<ScoreHistoryView[]>(`/api/v1/assets/${symbol.toUpperCase()}/history`, {
    locale,
    query: { days },
  });
}

export async function apiCalendar(locale: string): Promise<CalendarEventView[]> {
  const raw = await apiGet<
    Array<Omit<CalendarEventView, 'flag' | 'originTimeZone' | 'unit'> & { unit: string }>
  >('/api/v1/calendar', { locale, query: { daysBack: 3, daysForward: 7 }, revalidate: 30 });

  return raw.map((e) => ({
    ...e,
    unit: UNIT[e.unit] ?? '',
    flag: FLAG[e.currency] ?? '',
    originTimeZone: ORIGIN_TZ[e.currency] ?? 'UTC',
  }));
}

export async function apiIndicators(locale: string) {
  return apiGet<IndicatorView[]>('/api/v1/indicators', { locale, revalidate: 3600 });
}

export async function apiMarketSnapshot(locale: string) {
  return apiGet<MarketSnapshotView>('/api/v1/market-snapshot', { locale });
}
