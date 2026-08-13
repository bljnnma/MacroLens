import { USE_API } from './client';
import * as api from './api';
import * as mock from './mock-adapter';
import type { Locale, Market } from '@/lib/mock/types';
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

/**
 * The single seam between the UI and its data.
 *
 * Set API_BASE_URL and every page reads the live .NET API; leave it unset and
 * the whole app runs on local fixtures. Deliberately no silent fallback from API
 * to mocks: a stakeholder demo that quietly serves stale fixtures while
 * appearing live is worse than one that fails visibly.
 */

export { USE_API };
export * from './types';

export async function fetchTopSetups(
  locale: Locale,
  limit = 8,
  market?: Market,
  sort: SetupSort = 'score'
): Promise<TopSetupView[]> {
  return USE_API
    ? api.apiTopSetups(locale, limit, market, sort)
    : mock.mockTopSetups(locale, limit, market, sort);
}

export async function fetchRankedAssets(locale: Locale): Promise<TopSetupView[]> {
  return USE_API ? api.apiRankedAssets(locale) : mock.mockRankedAssets(locale);
}

export async function fetchMeta(locale: Locale): Promise<MetaView> {
  return USE_API ? api.apiMeta(locale) : mock.mockMeta();
}

export async function fetchCot(locale: Locale): Promise<CotBoardView> {
  return USE_API ? api.apiCot(locale) : mock.mockCot();
}

export async function fetchCotDetail(locale: Locale, code: string): Promise<CotDetailView | null> {
  return USE_API ? api.apiCotDetail(locale, code) : mock.mockCotDetail(code);
}

export async function fetchSeasonality(locale: Locale): Promise<SeasonalityListView> {
  return USE_API ? api.apiSeasonality(locale) : mock.mockSeasonality();
}

export async function fetchSeasonalityDetail(
  locale: Locale,
  symbol: string
): Promise<SeasonalityView | null> {
  return USE_API ? api.apiSeasonalityDetail(locale, symbol) : mock.mockSeasonalityDetail(symbol);
}

export async function fetchTrend(locale: Locale): Promise<TrendBoardView> {
  return USE_API ? api.apiTrend(locale) : mock.mockTrend();
}

export async function fetchTrendDetail(
  locale: Locale,
  symbol: string
): Promise<TrendDetailView | null> {
  return USE_API ? api.apiTrendDetail(locale, symbol) : mock.mockTrendDetail(symbol);
}

export async function fetchHeatmap(
  locale: Locale,
  limit?: number,
  market?: Market
): Promise<HeatmapView> {
  return USE_API ? api.apiHeatmap(locale, limit, market) : mock.mockHeatmap(locale, limit, market);
}

export async function fetchAsset(locale: Locale, symbol: string): Promise<AssetDetailView | null> {
  return USE_API ? api.apiAsset(locale, symbol) : mock.mockAsset(locale, symbol);
}

export async function fetchAssetHistory(
  locale: Locale,
  symbol: string,
  days = 30
): Promise<ScoreHistoryView[]> {
  return USE_API ? api.apiAssetHistory(locale, symbol, days) : mock.mockAssetHistory(symbol, days);
}

export async function fetchCalendar(locale: Locale): Promise<CalendarEventView[]> {
  return USE_API ? api.apiCalendar(locale) : mock.mockCalendar(locale);
}

export async function fetchIndicators(locale: Locale): Promise<IndicatorView[]> {
  return USE_API ? api.apiIndicators(locale) : mock.mockIndicators(locale);
}

export async function fetchMarketSnapshot(locale: Locale): Promise<MarketSnapshotView> {
  return USE_API ? api.apiMarketSnapshot(locale) : mock.mockMarketSnapshot();
}

export async function fetchRecentReleases(
  locale: Locale,
  limit = 4
): Promise<CalendarEventView[]> {
  const events = await fetchCalendar(locale);
  return events
    .filter((e) => e.actual !== null)
    .sort((a, b) => b.releasedAt.localeCompare(a.releasedAt))
    .slice(0, limit);
}
