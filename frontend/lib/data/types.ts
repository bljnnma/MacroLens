import type { Bias, FactorCategory, Importance, Market } from '@/lib/mock/types';

// Re-exported so pages and the data layer share one name for it; the union is
// declared alongside Market because the mock engine has to honour it too.
export type { SetupSort } from '@/lib/mock/types';

/**
 * View types: every string is ALREADY localized.
 *
 * The API resolves locale server-side and returns single strings, so nothing
 * downstream of this layer ever sees a {mn, en} pair. The mock adapter projects
 * to the same shapes, which is what lets pages be written once against both.
 */

export interface TopSetupView {
  rank: number;
  symbol: string;
  name: string;
  market: Market;
  score: number;
  bias: Bias;
  coverage: number;
  isSufficient: boolean;
  /** True only when every weighted factor came from a provider. */
  isFullyReal: boolean;
  /** Share of the profile weight backed by provider data, 0-1. */
  realShare: number;
  dataAsOf: string;
}

export interface HeatmapFactorView {
  code: string;
  name: string;
  shortName: string;
  displayOrder: number;
  /** Column group. Factors arrive sorted so each category's columns are contiguous. */
  category: FactorCategory;
}

export interface HeatmapCellView {
  factorCode: string;
  normalizedScore: number | null;
  contribution: number;
  rawLabel: string;
  weight: number;
  available: boolean;
  inProfile: boolean;
}

export interface HeatmapRowView {
  symbol: string;
  name: string;
  market: Market;
  score: number;
  bias: Bias;
  cells: HeatmapCellView[];
}

export interface CotPointView {
  /** ISO date of the report's as-of Tuesday. */
  period: string;
  net: number;
}

export interface CotCurrencyView {
  currency: string;
  /** Net non-commercial contracts, thousands. NOT comparable across currencies. */
  net: number;
  weeklyChange: number | null;
  /** Rank within this currency's own 3-year window, 0–100. Comparable. */
  percentile: number;
  /** Same −2…+2 bands the heatmap uses, or null below a year of reports. */
  normalized: number | null;
  isExtreme: boolean;
  reportDate: string;
  history: CotPointView[];
}

export interface CotBoardView {
  reportDate: string | null;
  currencies: CotCurrencyView[];
}

export interface SeasonalMonthView {
  month: number;
  /** Mean monthly return over the whole history, percent. */
  allAverage: number;
  allPositive: number;
  allCount: number;
  /** Trailing ten occurrences. Null below the minimum sample. */
  recentAverage: number | null;
  recentPositive: number | null;
  recentCount: number | null;
  allStdDev: number;
  thisYear: number | null;
}

export interface SeasonalityView {
  symbol: string;
  year: number;
  sampleMonths: number;
  firstYear: number;
  source: string | null;
  months: SeasonalMonthView[];
}

export interface SeasonalitySummaryView {
  symbol: string;
  sampleMonths: number;
  /** Months whose direction held in ≥70% of years across the full history. */
  reliableMonths: number;
}

export interface SeasonalityListView {
  assets: SeasonalitySummaryView[];
}

export interface TrendPointView {
  date: string;
  close: number;
  sma3: number | null;
  sma14: number | null;
}

export interface TrendAssetView {
  symbol: string;
  close: number;
  asOf: string;
  /** Same −2…+2 the heatmap TREND cell shows — same normalizer. */
  score: number | null;
  sma3: number;
  sma14: number;
  /** Which series produced the closes, e.g. "GLD · alphaVantage". */
  source: string | null;
  history: TrendPointView[];
}

export interface TrendBoardView {
  asOf: string | null;
  assets: TrendAssetView[];
}

export interface TrendDetailView {
  symbol: string;
  close: number;
  dailyChange: number | null;
  asOf: string;
  score: number | null;
  sma3: number;
  sma14: number;
  source: string | null;
  history: TrendPointView[];
}

export interface CotWeekView {
  reportDate: string;
  /** Non-commercial open longs, in CONTRACTS — not thousands. */
  long: number;
  short: number;
  /** Longs minus shorts, in contracts. */
  net: number;
  /** Longs as a percentage of the two speculative legs, or null if neither is open. */
  longShare: number | null;
  shortShare: number | null;
  longChange: number | null;
  shortChange: number | null;
  /** Week-on-week move in the long share, in percentage points. */
  longShareChange: number | null;
}

export interface CotDetailView {
  code: string;
  net: number;
  weeklyChange: number | null;
  percentile: number;
  normalized: number | null;
  isExtreme: boolean;
  reportDate: string;
  windowHigh: CotPointView;
  windowLow: CotPointView;
  /** Up to five years of weekly points, oldest first — the scoring window. */
  history: CotPointView[];
  /** The same weeks with both legs intact. Empty until the leg sync has run. */
  weeks: CotWeekView[];
}

export interface HeatmapView {
  factors: HeatmapFactorView[];
  rows: HeatmapRowView[];
}

export interface FactorContributionView {
  factorCode: string;
  factorName: string;
  category: FactorCategory;
  rawValue: number | null;
  rawLabel: string;
  normalizedScore: number | null;
  weight: number;
  polarity: number;
  contribution: number;
  explanation: string;
  available: boolean;
  /** Per-currency readings behind the score — two for a pair, one for a USD-scoped factor. */
  readings: FactorReadingView[];
}

export interface FactorReadingView {
  currency: string;
  /** +1 base side, -1 quote side. */
  direction: number;
  normalizedScore: number;
  rawValue: number | null;
  label: string;
}

export interface AssetDetailView {
  symbol: string;
  name: string;
  market: Market;
  baseScore: number;
  score: number;
  bias: Bias;
  coverage: number;
  isSufficient: boolean;
  isFullyReal: boolean;
  realShare: number;
  profileName: string;
  profileVersion: number;
  engineVersion: string;
  dataAsOf: string;
  calculatedAt: string;
  factors: FactorContributionView[];
}

export interface ScoreHistoryView {
  date: string;
  score: number;
  bias: Bias;
  coverage: number;
}

export interface CalendarEventView {
  id: string;
  indicatorCode: string;
  factorCode: string;
  title: string;
  currency: string;
  flag: string;
  releasedAt: string;
  originTimeZone: string;
  importance: Importance;
  actual: number | null;
  forecast: number | null;
  previous: number | null;
  unit: string;
  biasFor: Bias | null;
}

export interface IndicatorView {
  code: string;
  factorCode: string;
  name: string;
  description: string;
  whyItMatters: string;
  howItAffects: string;
  category: FactorCategory;
  bandMinor: number;
  bandMajor: number;
  maxAgeDays: number;
  impact: Importance;
}

export interface MetaView {
  engineVersion: string;
  activeProfiles: string[];
  lastCalculation: string | null;
  dataAsOf: string | null;
  dataSource: string;
}

export interface MarketSnapshotView {
  strongestCurrency: string;
  strongestAvg: number;
  weakestCurrency: string;
  weakestAvg: number;
  riskRegime: 'on' | 'off';
  avgCoverage: number;
  assetCount: number;
  /** Assets scoring on every weighted factor — qualifies the average. */
  assetsAtFullCoverage: number;
  dataAsOf: string;
}

export interface CurrentUserView {
  id: string;
  email: string;
  timeZoneId: string;
  preferredLocale: string;
  roles: string[];
  isAdmin: boolean;
}

export type SyncSourceKind = 'series' | 'indicator';
export type SyncCadence = 'daily' | 'weekly' | 'monthly' | 'quarterly';

export interface SyncScheduleView {
  sourceKind: SyncSourceKind;
  sourceCode: string;
  sourceCurrency: string;
  cadence: SyncCadence;
  isEnabled: boolean;
  nextDueAt: string;
  lastAttemptAt: string | null;
  lastSuccessAt: string | null;
  /** Last time the poll actually changed a row — distinct from a successful poll. */
  lastChangeAt: string | null;
  consecutiveFailures: number;
  isOverdue: boolean;
  checkIntervalHours: number;
  overdueAfterDays: number;
  lastError: string | null;
}

export interface SyncStatusView {
  asOf: string;
  providerConfigured: boolean;
  overdueCount: number;
  failingCount: number;
  schedules: SyncScheduleView[];
}

export interface SyncSourceOutcomeView {
  sourceKind: SyncSourceKind;
  sourceCode: string;
  sourceCurrency: string;
  cadence: SyncCadence;
  succeeded: boolean;
  rowsChanged: number;
  nextDueAt: string;
  error: string | null;
}

export interface SyncTickResultView {
  ranAt: string;
  providerConfigured: boolean;
  sources: SyncSourceOutcomeView[];
  recalculated: boolean;
  assetsScored: number;
}
