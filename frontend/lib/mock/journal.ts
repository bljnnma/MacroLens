import type {
  ChecklistItem,
  EmotionKind,
  JournalTrade,
  Level,
  MistakeTag,
  RuleChecklist,
  Strategy,
  Trade,
  TradeJournalEntry,
} from '@/lib/journal/types';
import { sessionsAt } from '@/lib/journal/types';

/**
 * A fictional trader's last three months.
 *
 * Not noise. The generator deliberately plants the behaviour the detectors in
 * P3 are supposed to find — a revenge pattern after consecutive losses, risk
 * creeping up after drawdown, a genuine London-session edge, and worse results
 * when the pre-trade emotion was anything but calm. If the fixtures were random,
 * the first detector written against them would have nothing to detect and no
 * way to tell a working rule from a broken one.
 *
 * It also plants the gaps: trades with no pre-trade record, and imported trades
 * with no annotation at all. Those drive the states the UI has to handle
 * honestly rather than the happy path it would otherwise be designed around.
 */

const ACCOUNT_ID = 'acct-demo';
const STARTING_BALANCE = 10_000;
const DAYS = 90;

/** Deterministic PRNG — the same day always yields the same journal. */
function mulberry32(seed: number) {
  return () => {
    seed |= 0;
    seed = (seed + 0x6d2b79f5) | 0;
    let t = Math.imul(seed ^ (seed >>> 15), 1 | seed);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

interface SymbolSpec {
  symbol: string;
  price: number;
  /** Typical stop distance in price units. Defines what one R is worth. */
  stop: number;
  digits: number;
  /** Units per lot: 100,000 for a currency pair, 100 ounces for gold. */
  contractSize: number;
  /**
   * Account currency per unit of the quote currency.
   *
   * A one-point move is worth `contractSize` of the QUOTE currency, and the
   * account is in USD. For USD-quoted pairs that is 1; for USDJPY a point is
   * worth yen, so the value has to come back through the rate. Without this the
   * position sizes are wrong by two orders of magnitude and the whole
   * risk-management story the fixtures are meant to tell falls apart.
   */
  quoteToUsd: number;
  /** Round-turn cost per lot, in account currency. */
  costPerLot: number;
}

const SYMBOLS: SymbolSpec[] = [
  { symbol: 'EURUSD', price: 1.0865, stop: 0.0032, digits: 5, contractSize: 100_000, quoteToUsd: 1, costPerLot: 7 },
  { symbol: 'GBPUSD', price: 1.2712, stop: 0.0041, digits: 5, contractSize: 100_000, quoteToUsd: 1, costPerLot: 7 },
  { symbol: 'USDJPY', price: 152.4, stop: 0.62, digits: 3, contractSize: 100_000, quoteToUsd: 1 / 152.4, costPerLot: 7 },
  { symbol: 'XAUUSD', price: 2412.5, stop: 11.5, digits: 2, contractSize: 100, quoteToUsd: 1, costPerLot: 12 },
  { symbol: 'AUDUSD', price: 0.6588, stop: 0.0029, digits: 5, contractSize: 100_000, quoteToUsd: 1, costPerLot: 7 },
  { symbol: 'USDCAD', price: 1.3684, stop: 0.0035, digits: 5, contractSize: 100_000, quoteToUsd: 1 / 1.3684, costPerLot: 7 },
];

export const STRATEGIES: Strategy[] = [
  { id: 'str-breakout', name: { mn: 'Breakout', en: 'Level breakout' } },
  { id: 'str-pullback', name: { mn: 'Trend pullback', en: 'Trend pullback' } },
  { id: 'str-range', name: { mn: 'Range reversal', en: 'Range reversal' } },
  { id: 'str-news', name: { mn: 'Мэдээний дараах тренд', en: 'Post-news continuation' } },
];

export const CHECKLIST: RuleChecklist = {
  id: 'chk-core',
  version: 1,
  items: [
    { id: 'plan', label: { mn: 'Арилжааг урьдчилан төлөвлөсөн', en: 'Trade was planned in advance' } },
    { id: 'risk', label: { mn: 'Эрсдэл 1%-иас хэтрээгүй', en: 'Risk stayed at or below 1%' } },
    { id: 'stop', label: { mn: 'Stop loss байрлуулсан', en: 'Stop loss placed before entry' } },
    { id: 'level', label: { mn: 'Түвшин урьдчилан тэмдэглэсэн', en: 'Level was marked beforehand' } },
    { id: 'news', label: { mn: 'Мэдээний цагийг шалгасан', en: 'Checked the release calendar' } },
  ],
};

export const MISTAKE_TAGS: MistakeTag[] = [
  { code: 'no-stop', label: { mn: 'Stop loss тавиагүй', en: 'No stop loss' } },
  { code: 'moved-stop', label: { mn: 'Stop loss-оо холдуулсан', en: 'Moved the stop' } },
  { code: 'oversized', label: { mn: 'Позицын хэмжээ хэт их', en: 'Position too large' } },
  { code: 'early-exit', label: { mn: 'Эрт гарсан', en: 'Exited too early' } },
  { code: 'chased', label: { mn: 'Үнэ хөөж орсон', en: 'Chased the move' } },
  { code: 'no-plan', label: { mn: 'Төлөвлөгөөгүй орсон', en: 'Entered without a plan' } },
  { code: 'against-trend', label: { mn: 'Трендийн эсрэг', en: 'Traded against the trend' } },
];

/**
 * The demo trader writes in Mongolian, and only in Mongolian.
 *
 * Not an oversight: what the trader types is theirs, and nobody writes their
 * trade reflection twice for a language switcher. Only system-supplied
 * content — strategy names, checklist rules, mistake tags — carries mn/en.
 */
const ENTRY_REASONS: Record<string, string> = {
  'str-breakout': 'Үнэ өдрийн дээд түвшнийг сэтэлж, арилжааны хэмжээ нэмэгдсэн.',
  'str-pullback': 'Үнэ 20 EMA рүү pullback хийсний дараа тренд дагаж орсон.',
  'str-range': 'Үнэ range-ийн доод хязгаараас эргэсэн.',
  'str-news': 'Мэдээний дараах чиглэл тогтсоны дараа оров.',
};

const REFLECTIONS_GOOD = [
  'Төлөвлөгөөгөө дагасан. Гарах цэгээ урьдчилан тогтоосон нь тусалсан.',
  'Орох түвшин тодорхой байсан. Хүлээсэн нь зөв шийдвэр байлаа.',
  'Позицын хэмжээг зөв сонгосон тул төлөвлөгөөний дагуу барьж чадсан.',
];

const REFLECTIONS_BAD = [
  'Өмнөх алдагдлаа нөхөх гэж яарсан. Хүлээх ёстой байсан.',
  'Түвшин тодорхойгүй байхад оров. Төлөвлөгөө байгаагүй.',
  'Хэмжээгээ хоёр дахин нэмсэн нь буруу байлаа.',
  'Мэдээ гарах цагийг шалгалгүй орсон. Дараа нь календарь шалгаж хэвшинэ.',
];

function pick<T>(rand: () => number, items: T[]): T {
  return items[Math.floor(rand() * items.length)];
}

function round(value: number, digits: number): number {
  const factor = 10 ** digits;
  return Math.round(value * factor) / factor;
}

/**
 * Midnight UTC today. Quantised so a render at 09:00 and one at 09:01 produce
 * byte-identical fixtures — otherwise the server and the client would disagree
 * and React would report a hydration mismatch.
 */
function today(): Date {
  const now = new Date();
  return new Date(Date.UTC(now.getUTCFullYear(), now.getUTCMonth(), now.getUTCDate()));
}

function buildTrades(): JournalTrade[] {
  const end = today();
  const rand = mulberry32(Math.floor(end.getTime() / 86_400_000));

  const rows: JournalTrade[] = [];
  let balance = STARTING_BALANCE;
  let lossStreak = 0;
  let previousClose: Date | null = null;
  let index = 0;

  for (let dayOffset = DAYS; dayOffset >= 0; dayOffset--) {
    const day = new Date(end.getTime() - dayOffset * 86_400_000);
    const weekday = day.getUTCDay();
    if (weekday === 0 || weekday === 6) continue;

    // Most days are one or two trades. The tail is the interesting part: a few
    // days where the trader clearly could not stop.
    const roll = rand();
    const tradesToday = roll > 0.93 ? 5 : roll > 0.82 ? 3 : roll > 0.45 ? 2 : roll > 0.2 ? 1 : 0;

    for (let n = 0; n < tradesToday; n++) {
      const spec = pick(rand, SYMBOLS);

      // Revenge: straight back in after two losses, oversized, usually wrong.
      const isRevenge = lossStreak >= 2 && rand() > 0.55;

      const openedAt = nextOpen(day, previousClose, isRevenge, rand);
      const holdMinutes = isRevenge ? 8 + Math.floor(rand() * 40) : 25 + Math.floor(rand() * 260);
      const closedAt = new Date(openedAt.getTime() + holdMinutes * 60_000);

      // Risk creeps with drawdown — the pattern the trader cannot see in a
      // spreadsheet but that shows up immediately once it is measured.
      const baseRisk = 0.01;
      const riskPercent = isRevenge
        ? 0.025
        : lossStreak >= 2
          ? 0.02
          : lossStreak === 1
            ? 0.015
            : baseRisk;

      const emotionBefore = chooseEmotion(rand, isRevenge, lossStreak);
      const sessions = sessionsAt(openedAt.toISOString());
      const inLondon = sessions.includes('london');

      const winChance = probabilityOfWin(emotionBefore, inLondon, isRevenge);
      const won = rand() < winChance;

      // Losses cluster near -1R because the stop is where it was put. Wins vary
      // because taking profit is a decision, and this trader takes it early.
      const rMultiple = won ? 0.6 + rand() * 1.9 : -(0.85 + rand() * 0.35);

      const riskAmount = balance * riskPercent;
      // Size follows from the stop, not the other way round. That is the whole
      // discipline the risk column is meant to make visible.
      const valuePerLot = spec.stop * spec.contractSize * spec.quoteToUsd;
      const volume = round(Math.max(0.01, riskAmount / valuePerLot), 2);
      const cost = -(volume * spec.costPerLot);
      const swap = holdMinutes > 600 ? -round(volume * 2.4, 2) : 0;
      const netPnl = round(riskAmount * rMultiple + cost + swap, 2);

      balance = round(balance + netPnl, 2);

      const direction = rand() > 0.5 ? 'buy' : 'sell';
      const sign = direction === 'buy' ? 1 : -1;
      const entryPrice = round(spec.price * (1 + (rand() - 0.5) * 0.012), spec.digits);
      const stopLoss = round(entryPrice - sign * spec.stop, spec.digits);
      const exitPrice = round(entryPrice + sign * spec.stop * rMultiple, spec.digits);

      // Imported rows the trader has not come back to. The journal has to show
      // these as unfinished rather than pretending they are complete.
      const isUnreviewed = rand() > 0.88;
      // And rows where the trade was logged but the pre-trade state was not.
      const missedPreTrade = !isUnreviewed && rand() > 0.82;

      const trade: Trade = {
        id: `trade-${String(++index).padStart(3, '0')}`,
        accountId: ACCOUNT_ID,
        symbol: spec.symbol,
        direction,
        volume,
        entryPrice,
        exitPrice,
        openedAt: openedAt.toISOString(),
        closedAt: closedAt.toISOString(),
        stopLoss,
        // A target is part of the plan, not a consequence of the result. Setting
        // it only on winners would make "exited too early" impossible to see.
        takeProfit: round(entryPrice + sign * spec.stop * 2, spec.digits),
        netPnl,
        commission: round(cost, 2),
        swap,
        riskPercent,
        source: isUnreviewed ? 'mt5' : 'manual',
        externalTicket: isUnreviewed ? `${41_000_000 + index * 137}` : null,
      };

      rows.push({
        trade,
        journal: buildEntry(rand, trade, {
          isUnreviewed,
          missedPreTrade,
          emotionBefore,
          isRevenge,
          won,
        }),
      });

      lossStreak = won ? 0 : lossStreak + 1;
      previousClose = closedAt;
    }
  }

  // Newest first — the journal is read backwards from the last trade.
  return rows.reverse();
}

function nextOpen(
  day: Date,
  previousClose: Date | null,
  isRevenge: boolean,
  rand: () => number
): Date {
  if (isRevenge && previousClose && sameUtcDay(previousClose, day)) {
    // Straight back in. The gap is the signal.
    return new Date(previousClose.getTime() + (3 + Math.floor(rand() * 17)) * 60_000);
  }

  const hour = 6 + Math.floor(rand() * 12);
  const minute = Math.floor(rand() * 60);
  const opened = new Date(day.getTime() + hour * 3_600_000 + minute * 60_000);

  if (previousClose && opened <= previousClose) {
    return new Date(previousClose.getTime() + (20 + Math.floor(rand() * 90)) * 60_000);
  }

  return opened;
}

function sameUtcDay(a: Date, b: Date): boolean {
  return (
    a.getUTCFullYear() === b.getUTCFullYear() &&
    a.getUTCMonth() === b.getUTCMonth() &&
    a.getUTCDate() === b.getUTCDate()
  );
}

function chooseEmotion(rand: () => number, isRevenge: boolean, lossStreak: number): EmotionKind {
  if (isRevenge) return 'revenge';
  if (lossStreak >= 2 && rand() > 0.5) return 'fear';

  const roll = rand();
  if (roll > 0.62) return 'calm';
  if (roll > 0.46) return 'fomo';
  if (roll > 0.34) return 'greed';
  if (roll > 0.24) return 'overconfidence';
  if (roll > 0.14) return 'fear';
  return 'calm';
}

/**
 * The edge the analytics phase is meant to surface, planted here so it can be
 * measured: composure and session both matter, and revenge trades are close to
 * a coin flip with a worse payoff.
 */
function probabilityOfWin(emotion: EmotionKind, inLondon: boolean, isRevenge: boolean): number {
  if (isRevenge) return 0.29;

  const base =
    emotion === 'calm' ? 0.58 : emotion === 'greed' || emotion === 'overconfidence' ? 0.42 : 0.36;

  return inLondon ? base + 0.09 : base - 0.04;
}

function buildEntry(
  rand: () => number,
  trade: Trade,
  context: {
    isUnreviewed: boolean;
    missedPreTrade: boolean;
    emotionBefore: EmotionKind;
    isRevenge: boolean;
    won: boolean;
  }
): TradeJournalEntry {
  const empty: TradeJournalEntry = {
    tradeId: trade.id,
    strategyId: null,
    entryReason: '',
    emotionBefore: null,
    emotionAfter: null,
    stressLevel: null,
    confidenceLevel: null,
    checklistVersion: null,
    checklistResults: {},
    reflection: '',
    mistakeTags: [],
    selfRating: null,
  };

  if (context.isUnreviewed) return empty;

  const strategy = context.isRevenge ? 'str-news' : pick(rand, STRATEGIES).id;

  // Discipline and outcome move together, which is the correlation the
  // psychology score will later have to earn rather than assume.
  const adherence = context.isRevenge ? 0.25 : context.won ? 0.88 : 0.6;

  // Two of the five rules are checkable against the trade itself, so they are
  // answered from it rather than rolled. A row claiming "risk stayed under 1%"
  // beside a 2% risk figure is not a fixture quirk — it teaches the reader that
  // the checklist means nothing, and it would hand the P3 detectors a signal
  // that contradicts the facts it is supposed to be derived from.
  const checkable: Record<string, boolean> = {
    risk: (trade.riskPercent ?? 1) <= 0.01,
    stop: trade.stopLoss !== null,
  };

  const checklistResults = Object.fromEntries(
    CHECKLIST.items.map((item: ChecklistItem) => [
      item.id,
      checkable[item.id] ?? rand() < adherence,
    ])
  );

  const level = (value: number): Level => Math.min(5, Math.max(1, Math.round(value))) as Level;

  const bad = trade.netPnl < 0;

  return {
    tradeId: trade.id,
    strategyId: strategy,
    entryReason: ENTRY_REASONS[strategy] ?? '',
    // Not every trade gets written up. The ones that do skew towards the ones
    // that hurt, which is true of real journals and shapes the empty states.
    reflection: rand() > (bad ? 0.25 : 0.55) ? pick(rand, bad ? REFLECTIONS_BAD : REFLECTIONS_GOOD) : '',
    emotionBefore: context.missedPreTrade ? null : context.emotionBefore,
    emotionAfter: context.won ? 'calm' : pick(rand, ['fear', 'revenge'] as EmotionKind[]),
    stressLevel: context.missedPreTrade ? null : level(context.isRevenge ? 5 : 1 + rand() * 4),
    confidenceLevel: context.missedPreTrade ? null : level(1 + rand() * 4),
    checklistVersion: context.missedPreTrade ? null : CHECKLIST.version,
    checklistResults: context.missedPreTrade ? {} : checklistResults,
    mistakeTags: chooseMistakes(rand, context.isRevenge, context.won),
    selfRating: level(context.isRevenge ? 1 : context.won ? 3 + rand() * 2 : 1 + rand() * 3),
  };
}

function chooseMistakes(rand: () => number, isRevenge: boolean, won: boolean): string[] {
  if (isRevenge) return ['oversized', 'no-plan', 'chased'].filter(() => rand() > 0.25);
  if (won) return rand() > 0.8 ? ['early-exit'] : [];

  const candidates = ['moved-stop', 'against-trend', 'chased', 'no-plan', 'early-exit'];
  return candidates.filter(() => rand() > 0.82);
}

let cache: JournalTrade[] | null = null;

export function getJournalTrades(): JournalTrade[] {
  cache ??= buildTrades();
  return cache;
}
