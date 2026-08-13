# Trading Psychology & Journal — module design

Status: **P0 shipped. P1 UI shipped on fixtures.** P2–P6 are planned, not built.

P0 delivered: Identity with Guid keys and clean table names, bearer tokens
exchanged for an httpOnly cookie, session refresh in middleware, the
public/private fetch split, the `IUserOwned` tenancy guard with its model test,
and all six admin endpoints behind an authorization policy applied by route
convention. Sign-in and sign-up pages in mn/en. No journal entity exists yet —
the guard rails were built first, deliberately.

P1 UI delivered: the journal domain types, a seeded fixture generator carrying
real behavioural patterns, the `lib/data/journal.ts` seam, and the Journal list
and Trade Review screens with a keyboard-first quick-entry drawer, in mn/en. No
backend yet — see §4.5b.

MacroScore analyses the market. This module analyses the trader. It is not a
trade log with feelings attached — the log is the raw material, and the product
is what the platform can tell you about your own behaviour that you cannot see
yourself.

---

## 1. Why this module changes the platform's shape

Everything built before it shares one property: the data is the same for
everybody. CPI is CPI. A journal breaks that.

| | MacroScore (§1–§8 of architecture.md) | Journal |
|---|---|---|
| Whose data | Public — one global dataset | Private — one dataset per trader |
| Writes | Ingestion worker only | The user, constantly |
| Reads | Cached, shared | Must never be shared |
| Cost of a bug | A wrong score | **Someone's financial history leaks** |

Two consequences follow immediately, and both are the reason P0 exists before
any journal feature:

1. **Authentication stops being a backlog item.** Six admin endpoints were
   unauthenticated for the whole macro phase and that was defensible — there was
   nothing private to protect. It stops being defensible here.
2. **The shared fetch cache becomes a data-leak vector.** See §3.2.

---

## 2. Decisions taken

| Question | Decision | Consequence |
|---|---|---|
| AI coach | **Not in the first phase** | Coach ships as deterministic findings plus templated text, the same shape as `Explanations.cs`. Whether an LLM ever phrases them is deferred, not settled. |
| Accounts | **ASP.NET Core Identity** | No external dependency, no per-seat cost. We own password reset, email confirmation and session safety. |
| MT5 | **Dropped (2026-08-09)** — journal is manual-entry-first | The EA design in §5.4 was fully worked out and then descoped: the user judged that traders won't take on the terminal/allowlist setup, and the module's value is the psychology annotations, which are manual regardless. §5.4 is kept as the record to start from if demand ever appears. |
| First release | **P0 + P1** | Auth and the journal itself. No scores, no detectors, no coach. |

### Why scores come last

A psychology score is an aggregation of detectors. Building the score before the
detectors means guessing weights against no data, then re-tuning everything once
real trades arrive. That path was already walked once on the macro side —
profile v1 to v2 retired four of nine factors — and it is avoidable here by
collecting data first.

### On the "no AI" rule

The founding constraint is: no AI, no signals, no price prediction; every score
explainable through factor contributions. Behavioural feedback is a different
domain from price prediction, so a coach is not automatically a violation. But
the *discipline* transfers: whatever the coach eventually says must be traceable
to specific trades. The first phase honours this by having no model at all.

### Behavioural feedback is not investment advice

The coach talks about process — "you size up after losses", "take a break after
two losers". It never talks about positions. This is a product boundary, not a
copy guideline.

---

## 3. P0 — the user system

### 3.1 Where the token lives

`lib/data/client.ts` records a property worth keeping: every API call happens in
a Server Component, so the browser never sees the API's address. Auth must not
break that.

```
Browser ──httpOnly cookie──> Next route handler ──Bearer──> .NET API
```

- .NET issues bearer + refresh tokens (`MapIdentityApi`).
- A Next route handler exchanges credentials for tokens and stores them in an
  httpOnly, secure, SameSite=Lax cookie.
- Server Components read the cookie and attach `Authorization` themselves.

The browser never holds a token in JavaScript and never learns the API origin.

### 3.2 The fetch cache is a leak, not an optimisation

`apiGet` uses `next: { revalidate: 60 }`. That cache is **keyed by URL and shared
across users**. `/api/v1/journal/trades` cached for 60 seconds serves one
trader's history to the next visitor.

This is not hypothetical. Adding the `readings` field already produced a
cross-request bug through this exact cache: warm entries kept serving bodies that
predated the field, and one symbol crashed while another worked. That was a
missing property. Here it would be someone's P/L.

**Rule: the private path cannot be told to cache.** `apiGet` splits in two:

| | `apiGetPublic` | `apiGetPrivate` |
|---|---|---|
| Cache | `revalidate` allowed | `cache: 'no-store'`, not configurable |
| Auth | none | token required, throws without one |
| Used by | macro pages | journal and psychology pages |

The private variant takes no cache option at all, so the mistake cannot be made.

### 3.3 Tenancy is enforced by the model, not by discipline

The likely failure is a handler that forgets `.Where(x => x.UserId == me)`. One
omission in one query is a breach.

- `IUserOwned` marker interface carrying `UserId`.
- An EF Core **global query filter** applied to every `IUserOwned` type, driven
  by a scoped `ICurrentUser` — the same shape as the existing `ILocaleContext`.
- A test that reads the EF model and asserts every `IUserOwned` entity type has a
  filter registered. Add a table, forget the filter, the build goes red.

Writes need the mirror of this: `SaveChanges` stamps `UserId` on new
`IUserOwned` rows from `ICurrentUser` rather than trusting the request body.

### 3.4 What stays public

Macro endpoints stay anonymous — CPI is not private, and the marketing surface
of the product depends on being readable without an account. The six admin
endpoints get `RequireAuthorization("Admin")`.

The development admin account is seeded from configuration
(`Admin:Email` / `Admin:Password` in user-secrets). If it is unset, no admin user
exists and the admin endpoints are simply unreachable. No credential is ever
hardcoded, and none is ever logged — the same rule the FRED key already follows.

---

## 4. P1 — the journal

### 4.1 Domain

```
TradingAccount   userId, broker, label, currency, timezone
Trade            ← the broker's fact
    symbol, direction, volume, entryPrice, exitPrice,
    openedAt, closedAt (UTC), grossPnl, commission, swap, netPnl,
    stopLoss, takeProfit, riskAmount, riskPercent,
    source: Manual | Mt5Import, externalTicket?, importBatchId?
TradeJournal     ← the trader's annotation, 1:1 with Trade, its own row
    strategyId, entryReason,
    emotionBefore, emotionAfter, stressLevel, confidenceLevel,
    checklistVersionId, checklistResults (jsonb),
    reflection, mistakeTags[], selfRating
Strategy, RuleChecklist + ChecklistItem, MistakeTag
```

### 4.2 Rules (continuing R1–R4 from architecture.md)

- **J1 — the fact and the annotation are separate rows.** Re-importing a
  statement overwrites broker data and must never touch what the trader wrote.
  One table would destroy reflections on every re-import.
- **J2 — a checklist freezes once used.** Editing a checklist that already
  scored trades would rewrite history, exactly as editing a used scoring profile
  would (R3).
- **J3 — every user-owned entity carries `UserId` and a query filter** (§3.3).
- **J4 — money is `decimal` in the account's currency.** Never `double`.

### 4.3 Two things that are cheap now and expensive later

**Timezone.** P3 wants to say "your best trades are in the London session".
That requires knowing the trader's session boundaries. Store UTC plus the
account's timezone from the first row; retrofitting it makes every historical
session claim wrong.

**Currency.** Aggregating two accounts in different currencies needs FX. The
conversion is deferred; the currency column is not.

### 4.4 API

```
POST     /api/v1/journal/trades
GET      /api/v1/journal/trades?from=&to=&symbol=&outcome=&page=
GET      /api/v1/journal/trades/{id}
PATCH    /api/v1/journal/trades/{id}
DELETE   /api/v1/journal/trades/{id}
PUT      /api/v1/journal/trades/{id}/reflection
GET|POST /api/v1/journal/strategies
GET|POST /api/v1/journal/checklists
GET      /api/v1/journal/accounts
GET      /api/v1/journal/summary
```

Same vertical slice shape as the rest: `Features/Journal/…`, `IEndpoint`,
EF Core inside the handler, no repository.

### 4.5 Localization

System content (mistake taxonomy, checklist templates) uses `LocalizedText`,
mn/en, like everything else.

**User-written text is single-language free text.** Nobody writes their trade
reflection twice.

### 4.5b The journal ships on fixtures first

The macro side was built frontend-first against `lib/mock/`, and the journal
follows it: the screens exist and are usable before a single endpoint does.

`lib/data/journal.ts` holds one constant, `JOURNAL_USES_API`. It is a single
switch rather than a check per call because two things must flip at the same
instant: reads start hitting the API, **and** the pages start requiring a
signed-in trader. Separating those is precisely how a private surface ends up
served to anonymous visitors, so they are the same line of code.

Until it flips, the journal is a labelled demo. The banner says the trades are
invented, and the quick-entry drawer says plainly that nothing is stored — a
form that looks live and silently discards is worse than one that admits it.

**The fixtures are not noise.** They plant the behaviour P3 has to detect:
revenge entries within minutes of a second consecutive loss, risk stepping
1% → 1.5% → 2% through a drawdown, a real London-session edge, and worse
outcomes when the pre-trade emotion was anything but calm. Random fixtures would
let a broken detector look exactly like a working one. They also plant the gaps —
imported rows nobody annotated, and trades where the pre-trade state was never
captured — so the UI is designed around the states it will actually meet.

Two fixture rules earned themselves during the first render:

- **Position size follows from the stop**, through contract size and the quote
  currency. The first draft was out by an order of magnitude and put 6.87 lots on
  a $10,000 account, which would have made the risk column meaningless.
- **Checklist answers that the trade can verify are read from the trade**, not
  rolled. A row claiming "risk stayed under 1%" beside a 2% risk figure teaches
  the reader that the checklist means nothing, and hands P3 a signal that
  contradicts its own evidence.

### 4.6 Capture is two moments, not one form

The stated goal is fast input, and that is a structural requirement rather than a
styling one:

- **Before the trade, ~15 seconds:** emotion, stress, checklist. Anything slower
  does not get filled in, and unfilled pre-trade state makes every later
  detector blind.
- **After, when calm:** reflection, mistake tags, rating.

So: a keyboard-first quick-entry drawer, and a separate full review page. A
single long form is the standard way this kind of module dies.

### 4.7 Testing

There are no handler tests today — all 161 are pure functions. The journal is
write-heavy and tenant-scoped, which is where an integration harness finally
earns its cost.

Non-negotiable test: **user A cannot read user B's trades through any endpoint.**

---

## 5. Later phases

| Phase | Content |
|---|---|
| ~~P2~~ | ~~MT5 sync~~ — **dropped 2026-08-09**; design preserved in §5.4 |
| P3 | Behavioural detectors (pure functions) + Behavior Analytics screen |
| P4 | The five psychology scores + dashboard + trends |
| P5 | Emotional Calendar |
| P6 | Coach — templated text over P3 findings |

With P2 gone, P3 follows P1 directly. Nothing in the detector table below
depended on imported data — every signal reads from what manual entry captures
(risk %, timestamps, emotions, checklist, mistake tags). The one detector that
was already impossible (`moved-stop`, §5.4 trap 2) stays impossible, now for
lack of any automated SL history rather than lack of an EA.

### 5.1 Detectors must be arithmetic, not adjectives

Each detector is a pure function over a window of trades, testable against
synthetic fixtures the way `SyncCadencePolicy` is:

| Detector | Rule (tunable) | Data available |
|---|---|---|
| Revenge trading | Opened < N minutes after a loss, size > 1.5× own median | yes |
| Overtrading | Trades/day above own p90, or above the planned cap | yes |
| Risk creep after loss | Mean risk% after a loss vs after a win | yes |
| Consecutive-loss cliff | Win rate conditioned on loss-streak length | yes |
| Repeated mistakes | MistakeTag frequency trend | yes |
| Best conditions | Session × risk bucket × strategy performance | yes |
| **FOMO** | Needs to know the move already happened | **no — no intraday price feed** |

FOMO is self-reported only until the platform has intraday prices. Saying so is
better than shipping a detector that guesses.

### 5.2 Small samples are the main threat to credibility

"70% of your losses happen when you feel fear" is not a finding at 14 trades.

- Every detector declares a minimum sample and reports *insufficient data*
  rather than a weak conclusion.
- No psychology score is shown below ~20 closed trades.

This is the same commitment the macro side already makes with `coverage` and
`isSufficient`: an honest gap beats a confident guess.

### 5.3 The five scores reuse the scoring engine's shape

Base 50, weighted contributions, `50 + Σ`, a versioned engine, factor rows that
snapshot their inputs.

One real difference: macro factors are **cross-sectional** — a currency is
ranked against other currencies. Psychology is **self-referential** — you are
ranked against your own past. That makes the baseline small and noisy, which is
what §5.2 exists to contain.

### 5.4 MT5 sync — designed, then dropped (kept as the record)

Decided 2026-08-09 after the "account + investor password" discussion, and
**descoped the same day**: the user's judgement is that traders won't take on
the setup, and the module's core value — the psychology annotations — is manual
either way. Everything below is preserved so a future revival starts from a
settled design instead of rediscovering the traps.

Consequences of the drop for P1: no deal→trade aggregator, no `IngestToken`,
no import endpoint. `Trade.source` / `externalTicket` stay in the schema — they
cost nothing and keep the door open.

#### Why not server-side login

MT5 has no public cloud API. The only login surfaces are the terminal itself,
the broker-licensed Manager/Web API (brokers do not hand it out), and the
`MetaTrader5` Python package — which is not a network client but a remote
control for a **running Windows terminal**, one terminal per logged-in account.
Serving N users that way means operating N Windows terminals. That is a farm,
not a feature. An investor password does work for read-only login, but only
through those same surfaces.

#### Decisions

| Question | Decision |
|---|---|
| Primary transport | **MQL5 EA push**: an EA inside the trader's own terminal posts trades to our API |
| Fallback | **Statement upload** — first-time backfill, and gaps from when the terminal was closed |
| Broker credentials | **Never stored, never transmitted to us.** We issue our own per-account ingest token instead |
| Where the domain work lands | **P1** owns the deal→trade aggregator and ingest endpoint; P2 is only transport (the EA itself, the statement parser) |
| Cloud bridge (MetaApi etc.) | Optional later, for phone-only traders. Credentials go to the bridge, not to us |

The credential posture mirrors the FRED key rule: the most defensible secret
store is the one that holds nothing. An ingest token is ours to mint and ours to
revoke; an investor password is someone's account read access, forever, until
they change it at the broker.

#### The pipeline

```
MT5 terminal ──EA (WebRequest, ingest token)──> POST /api/v1/journal/import/mt5
                                                      │  batch of raw deals
                                                      ▼
                                            deal→trade aggregator (pure)
                                                      │  idempotent on dealTicket
                                                      ▼
                                            Trade rows (source: mt5)
                                            TradeJournal untouched (J1)
```

New pieces: `IngestToken` (hashed at rest, shown once, revocable),
`SyncState` per account (last deal ticket watermark, last seen at), and a
sync-status card in the UI that states plainly how stale the data is — the EA
only runs while the terminal is open, and pretending otherwise would be the
dashboard lying.

#### Three traps the aggregator must survive

1. **MT5 stores deals, we store positions.** One position is 1..n entry deals
   plus 1..n exit deals (partial closes). Group by `position_id`;
   volume-weighted average entry and exit; `netPnl = Σ(profit + commission +
   swap + fee)`. Balance/credit deals (deposits, withdrawals) are not trades and
   must be filtered out. This is where import bugs live, which is why the
   aggregator is a pure function with fixture tests in P1.
2. **SL/TP live on orders, not deals** — joined by `position_id` from order
   history, and only the *final* values survive. Consequence stated up front:
   the `moved-stop` detector cannot run on imported history; it needs either the
   trader's own annotation or a future EA that reports modifications live.
3. **Broker server time is not UTC** (typically UTC+2/+3 with DST), and the
   timestamps come through unlabeled. Store the raw stamp and the account's
   declared offset; a session analysis run on unshifted stamps would move every
   trade two hours and quietly falsify the "best in London" class of findings —
   the exact class P3 exists to produce.

#### Requirements on the EA (P2)

MQL5, roughly 200 lines. `OnTradeTransaction` for live pushes plus a periodic
`HistoryDealsGet` sweep from the watermark; batches signed with the ingest
token; the install guide must cover adding our host to the terminal's
`WebRequest` allowlist, which is the one manual step that cannot be automated.

What the EA needs to run — and what it does not:

- **Needs:** the terminal open, the EA attached to a chart, and our host in the
  `WebRequest` allowlist (Tools → Options → Expert Advisors).
- **Does not need: the Algo/AutoTrading button.** That button gates trade
  execution (`OrderSend` and friends), not EA execution — event handlers and
  `WebRequest` keep running with it off. Since this EA never trades, users can
  leave AutoTrading disabled permanently, and the terminal itself then
  guarantees the EA cannot place an order. Worth stating in the install guide:
  it is a trust property, not a limitation.

---

## 6. Risks

| Risk | Severity | Mitigation |
|---|---|---|
| Private data in the shared fetch cache | 🔴 | Private path refuses cache options (§3.2) |
| A query without a tenant filter | 🔴 | Global filter + model test (§3.3) |
| Owning password reset and sessions | 🟠 | Stay on the framework path; write no crypto |
| No handler test infrastructure | 🟠 | Built in P0 |
| Timezone or currency retrofitted later | 🟡 | Stored from the first row (§4.3) |
| Findings asserted from tiny samples | 🟡 | Minimum sample gates (§5.2) |
