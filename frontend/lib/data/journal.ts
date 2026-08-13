import {
  CHECKLIST,
  MISTAKE_TAGS,
  STRATEGIES,
  getJournalTrades,
} from '@/lib/mock/journal';
import {
  hasPreTradeRecord,
  outcomeOf,
  type JournalSummary,
  type JournalTrade,
  type TradeOutcome,
} from '@/lib/journal/types';

/**
 * The journal's seam, mirroring `lib/data/index.ts` for the macro side.
 *
 * The API does not exist yet, so every read here comes from fixtures. When the
 * P1 endpoints land, only this file changes.
 */

/**
 * Flips to true when the journal endpoints exist. It is deliberately a single
 * constant rather than a check per call, because two things have to happen at
 * the same moment: reads start hitting the API, and the pages start requiring a
 * signed-in trader. Splitting them is how a private surface ends up served to
 * anonymous visitors.
 */
export const JOURNAL_USES_API = false;

export type JournalMode = 'demo' | 'own';

/**
 * `demo` means these are somebody's invented trades and the UI must say so.
 * Nothing is written anywhere, so an editing control that looks live would be
 * lying about what it does.
 */
export function journalMode(): JournalMode {
  return JOURNAL_USES_API ? 'own' : 'demo';
}

export interface JournalFilters {
  outcome?: TradeOutcome;
  symbol?: string;
  /** Only trades whose pre-trade state was never recorded. */
  needsReview?: boolean;
}

export async function fetchJournalTrades(filters: JournalFilters = {}): Promise<JournalTrade[]> {
  return getJournalTrades().filter((row) => {
    if (filters.outcome && outcomeOf(row.trade) !== filters.outcome) return false;
    if (filters.symbol && row.trade.symbol !== filters.symbol) return false;
    if (filters.needsReview && hasPreTradeRecord(row.journal)) return false;
    return true;
  });
}

export async function fetchJournalTrade(id: string): Promise<JournalTrade | null> {
  return getJournalTrades().find((row) => row.trade.id === id) ?? null;
}

/**
 * The neighbours in the list, so Trade Review can move between trades without
 * sending the reader back to the table each time.
 */
export async function fetchTradeNeighbours(
  id: string
): Promise<{ previous: string | null; next: string | null }> {
  const rows = getJournalTrades();
  const index = rows.findIndex((row) => row.trade.id === id);

  if (index < 0) return { previous: null, next: null };

  return {
    // The list is newest first, so "previous" means the newer trade above it.
    previous: index > 0 ? rows[index - 1].trade.id : null,
    next: index < rows.length - 1 ? rows[index + 1].trade.id : null,
  };
}

/** Below this, a win rate is a coin-flip artefact rather than a fact about the trader. */
export const MIN_SAMPLE_FOR_RATE = 20;

export async function fetchJournalSummary(): Promise<JournalSummary> {
  const rows = getJournalTrades();

  const counts = { win: 0, loss: 0, breakeven: 0 };
  let netPnl = 0;
  let journaled = 0;
  let withChecklist = 0;
  let fullyTicked = 0;

  for (const { trade, journal } of rows) {
    counts[outcomeOf(trade)]++;
    netPnl += trade.netPnl;
    if (hasPreTradeRecord(journal)) journaled++;

    const answers = Object.values(journal.checklistResults);
    if (answers.length > 0) {
      withChecklist++;
      if (answers.every(Boolean)) fullyTicked++;
    }
  }

  const decided = counts.win + counts.loss;

  return {
    tradeCount: rows.length,
    winCount: counts.win,
    lossCount: counts.loss,
    breakevenCount: counts.breakeven,
    netPnl: Math.round(netPnl * 100) / 100,
    // Null rather than a small-sample number. The same commitment the macro
    // side makes with coverage: an honest gap beats a confident guess.
    winRate: rows.length >= MIN_SAMPLE_FOR_RATE && decided > 0 ? counts.win / decided : null,
    journaledShare: rows.length === 0 ? 0 : journaled / rows.length,
    checklistAdherence: withChecklist === 0 ? null : fullyTicked / withChecklist,
    from: rows.at(-1)?.trade.openedAt ?? new Date().toISOString(),
    to: rows[0]?.trade.closedAt ?? new Date().toISOString(),
  };
}

export async function fetchJournalCatalogue() {
  return { strategies: STRATEGIES, checklist: CHECKLIST, mistakeTags: MISTAKE_TAGS };
}
