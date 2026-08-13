import type { LocalizedText } from '@/lib/mock/types';

/**
 * The journal's shapes, kept apart from the macro fixtures.
 *
 * Macro data describes the world; this describes one trader. Sharing a types
 * file would blur a boundary that the database, the cache policy and the
 * authorization rules all take seriously.
 */

export type TradeDirection = 'buy' | 'sell';

/** Where the row came from. Imported rows are broker facts and are not editable. */
export type TradeSource = 'manual' | 'mt5';

export type TradeOutcome = 'win' | 'loss' | 'breakeven';

/**
 * The six the trader picks from before entering. Deliberately short: a list
 * long enough to need scrolling does not get filled in during the fifteen
 * seconds before a trade.
 */
export type EmotionKind = 'calm' | 'fear' | 'greed' | 'fomo' | 'revenge' | 'overconfidence';

export const EMOTIONS: EmotionKind[] = [
  'calm',
  'fear',
  'greed',
  'fomo',
  'revenge',
  'overconfidence',
];

/** Which emotions the product treats as a warning rather than a neutral state. */
export const RISKY_EMOTIONS: EmotionKind[] = ['fear', 'fomo', 'revenge', 'overconfidence'];

/** 1–5. Reported, never inferred. */
export type Level = 1 | 2 | 3 | 4 | 5;

export interface Strategy {
  id: string;
  name: LocalizedText;
}

export interface ChecklistItem {
  id: string;
  label: LocalizedText;
}

export interface RuleChecklist {
  id: string;
  version: number;
  items: ChecklistItem[];
}

export interface MistakeTag {
  code: string;
  label: LocalizedText;
}

/**
 * The broker's fact. Every field here is something a statement can state.
 */
export interface Trade {
  id: string;
  accountId: string;
  symbol: string;
  direction: TradeDirection;
  volume: number;
  entryPrice: number;
  exitPrice: number;
  /** ISO 8601, UTC. The trader's session is derived, never stored. */
  openedAt: string;
  closedAt: string;
  stopLoss: number | null;
  takeProfit: number | null;
  /** Account currency, after commission and swap. */
  netPnl: number;
  commission: number;
  swap: number;
  /** Share of account equity intended at entry, e.g. 0.01 for 1%. */
  riskPercent: number | null;
  source: TradeSource;
  externalTicket: string | null;
}

/**
 * The trader's annotation. Its own shape because re-importing a statement must
 * never destroy it — see docs/journal-module.md J1.
 */
export interface TradeJournalEntry {
  tradeId: string;
  strategyId: string | null;
  entryReason: string;
  emotionBefore: EmotionKind | null;
  emotionAfter: EmotionKind | null;
  stressLevel: Level | null;
  confidenceLevel: Level | null;
  checklistVersion: number | null;
  /** Item id to whether the trader ticked it. Absent id means unanswered. */
  checklistResults: Record<string, boolean>;
  reflection: string;
  mistakeTags: string[];
  /** The trader's own 1–5 verdict on how they executed, not on the result. */
  selfRating: Level | null;
}

/** What a screen actually renders: the fact and the annotation together. */
export interface JournalTrade {
  trade: Trade;
  journal: TradeJournalEntry;
}

export interface JournalSummary {
  tradeCount: number;
  winCount: number;
  lossCount: number;
  breakevenCount: number;
  netPnl: number;
  /** 0–1. Null below the minimum sample rather than a number nobody should read. */
  winRate: number | null;
  /** Share of trades carrying a full pre-trade record, 0–1. */
  journaledShare: number;
  /** Share of closed trades whose checklist was fully ticked, 0–1. Null if none had one. */
  checklistAdherence: number | null;
  from: string;
  to: string;
}

export function outcomeOf(trade: Trade): TradeOutcome {
  if (trade.netPnl > 0) return 'win';
  if (trade.netPnl < 0) return 'loss';
  return 'breakeven';
}

/**
 * A trade is only useful to the behavioural work if the pre-trade state was
 * captured. Recorded afterwards, emotion is a memory of the result.
 */
export function hasPreTradeRecord(entry: TradeJournalEntry): boolean {
  return entry.emotionBefore !== null && entry.stressLevel !== null;
}

/**
 * Sessions in UTC. Boundaries are the conventional ones and overlap on purpose —
 * a trade at 14:00 UTC is in both London and New York, which is the fact worth
 * showing rather than a tidy single label.
 */
export type SessionName = 'sydney' | 'tokyo' | 'london' | 'newyork';

const SESSION_HOURS: Record<SessionName, [number, number]> = {
  sydney: [21, 6],
  tokyo: [0, 9],
  london: [7, 16],
  newyork: [12, 21],
};

export function sessionsAt(iso: string): SessionName[] {
  const hour = new Date(iso).getUTCHours();

  return (Object.keys(SESSION_HOURS) as SessionName[]).filter((name) => {
    const [open, close] = SESSION_HOURS[name];
    // Sydney wraps midnight, so the comparison has to as well.
    return open <= close ? hour >= open && hour < close : hour >= open || hour < close;
  });
}
