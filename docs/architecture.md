# Macro Scorecard — Architecture (v2)

> Status: **design only**, no implementation code yet.
> Supersedes v1. Incorporates the 12 refinement decisions.

---

## 0. Product framing

A **global macroeconomic scoring platform for Forex traders**.

- The scoring engine is market-agnostic and globally applicable.
- The *audience* is Mongolian; the *domain* is not. No Mongolian macro data, no MNT, no BoM, no domestic indicators anywhere in the model.
- Mongolian-first shows up in exactly two places: **UI language** and **default display timezone**. Nowhere in the domain model.

Non-goals: broker, charting, AI, signals, price prediction.

### 0.1 MVP asset universe (fixed)

| Asset | Market | Asset | Market |
|---|---|---|---|
| XAUUSD | Metals | USDCHF | Forex |
| EURUSD | Forex | USDCAD | Forex |
| GBPUSD | Forex | NZDUSD | Forex |
| USDJPY | Forex | DXY | DollarIndex |
| AUDUSD | Forex | NASDAQ | Index |

Crypto and XAGUSD are out of MVP scope. Currency universe: USD, EUR, GBP, JPY, AUD, CHF, CAD, NZD.

### 0.2 Data source (MVP)

> **Superseded by C3a and C2.** USD indicators and both market series are now
> backed by FRED and refreshed automatically on a per-source cadence (§6.5). The
> seven non-USD currencies remain on fixtures until C3b. The reasoning below is
> kept because it explains why the sequencing was right, not because it still
> describes the system.

**No external provider integration.** Data arrives via seeded JSON/CSV fixtures plus an admin ingestion endpoint.

This is the right sequencing call: it decouples the two hardest things in the project. The scoring engine and the UI can each be validated against known inputs with known expected outputs — see the golden-file fixtures in `scoring-spec.md` §8 — without a provider's rate limits, schema quirks, or outages sitting in the critical path. Provider integration becomes an ingestion-slice change later, behind an interface the engine never sees.

`IndicatorRelease.Source` already carries `Manual`, so seeded rows are auditable and distinguishable from imported ones from day one — no backfill needed when TradingEconomics or FRED lands.

---

## 1. Core domain principles (non-negotiable)

Every score must be **deterministic, reproducible, explainable, versioned**.

This drives four hard rules that constrain everything below:

| Rule | Consequence |
|---|---|
| **R1 — Contributors are pure functions** | No DB access, no `DateTime.Now`, no I/O inside a contributor. All data is loaded once into `ScoringContext` before evaluation. |
| **R2 — Nothing historical is ever mutated** | `AssetScores` / `AssetFactorScores` are append-only. No `UPDATE`, no `DELETE`. |
| **R3 — Scoring profiles are immutable once used** | Tuning weights creates profile **version N+1** and deactivates N. Editing a used profile silently rewrites history. |
| **R4 — Every factor row snapshots its inputs** | `RawValue` is stored, not re-derived. A later data revision must never change a past explanation. |

---

## 2. Localization

### 2.1 Two storage strategies, deliberately different

| Data | Storage | Why |
|---|---|---|
| Reference data — `Assets.Name`, `Indicators.Name`, `Indicators.Description`, `MarketSeries.Name`, `Factors.Name` | `jsonb` via owned type `LocalizedText { Mn, En }` | Small, hand-authored, editorial. Adding a locale is a data change, not a migration. |
| Runtime explanations — `AssetFactorScores.ExplanationMn` / `ExplanationEn` | Two `text` columns | Engine-generated, never arbitrarily expanded, high row volume. Flat columns index and project cheaper than jsonb, and materialized views select them directly. |

The split is intentional and should be stated in the code comments, because it otherwise looks like an inconsistency.

### 2.2 Locale resolution (backend)

Resolution order, implemented as scoped `ILocaleContext` set by middleware:

1. Authenticated user preference (future, JWT claim `locale`)
2. Cookie `NEXT_LOCALE`
3. `Accept-Language` header
4. Default `mn`

- Supported set is a **strict allowlist** `{ mn, en }`. Anything else falls back to `mn`.
- Cookie name is `NEXT_LOCALE` on both sides — `next-intl` already writes it, so the frontend and backend share one source of truth and the API client forwards it verbatim.
- Responses set `Vary: Accept-Language, Cookie` so any CDN/proxy caches per locale.
- **The API never returns `{mn, en}` pairs.** Projection to a single string happens in the handler, at the last moment.

### 2.3 UI constraints

- Font must carry full Mongolian Cyrillic (Ө, Ү, Ё). Inter / Noto Sans do.
- Mongolian strings run ~25–35% longer. No fixed-width badges or truncated bias labels.
- Factor codes (`CPI`, `NFP`, `RATE`) stay Latin in both locales — they are ticker-like identifiers, not prose.

---

## 3. Time

- All timestamps `timestamptz`, stored UTC, no exceptions.
- API returns ISO-8601 UTC. Zero server-side formatting.
- Frontend renders `Asia/Ulaanbaatar` (UTC+8) by default, user-togglable later.
- "Last updated" is rendered **relative** (`5 минутын өмнө`) — absolute times across a 12-hour offset are a reliable source of user confusion.

---

## 4. Data model

### 4.1 The `factor_code` namespace (naming change — read this first)

v1 used `IndicatorCode` on `ProfileWeights` and `AssetFactorScores`. That breaks under decision #6: `DXY`, `US10Y`, `VIX` are **series**, not indicator releases, yet they are legitimate scoring factors and legitimate heatmap columns.

Resolution: introduce one unified **factor** namespace.

- A **factor** is a scoring dimension — a heatmap column, a detail-page row, a weight key.
- A **contributor** implements exactly one factor.
- A contributor may read `IndicatorReleases`, `SeriesObservations`, or both.

```
factor RATE   ← InterestRateContributor    reads indicator releases
factor DXY    ← DollarStrengthContributor  reads market series
factor YIELD  ← YieldContributor           reads market series (US10Y_REAL)
factor CPI    ← InflationContributor       reads indicator releases
```

`ProfileWeights.FactorCode` and `AssetFactorScores.FactorCode` replace `IndicatorCode`. This is the only deviation from the stated naming, and it is what makes #6, #7 and #8 compose instead of collide.

---

### 4.2 Reference tables

**`factors`**

| Column | Type | Notes |
|---|---|---|
| id | uuid | |
| code | varchar(20) | unique — `RATE`, `CPI`, `GDP`, `PMI`, `NFP`, `RETAIL`, `DXY`, `YIELD`, `SENTIMENT`, `COT` |
| name | jsonb | LocalizedText |
| description | jsonb | LocalizedText — the education layer |
| category | smallint | Policy / Inflation / Growth / Labour / Sentiment / Positioning |
| **scope** | smallint | **CurrencyScoped / UsdScoped** — see `scoring-spec.md` §3.1 |
| display_order | int | heatmap column order |

**`assets`**

| Column | Type | Notes |
|---|---|---|
| id | uuid | |
| symbol | varchar(20) | unique, `XAUUSD` |
| name | jsonb | LocalizedText |
| market | smallint | Metals / Forex / **DollarIndex** / Index / Crypto |
| is_active | bool | |
| display_order | int | |

**`asset_currency_exposures`** — what makes the engine generic

| asset_id | currency_code | direction |
|---|---|---|
| EURUSD | EUR | +1 |
| EURUSD | USD | −1 |
| USDJPY | USD | +1 |
| USDJPY | JPY | −1 |
| XAUUSD | USD | −1 |
| NAS100 | USD | −1 |

Without this table every new pair is a code change. With it, adding GBPJPY is two rows.

**`indicators`**

| Column | Type | Notes |
|---|---|---|
| id | uuid | |
| code | varchar(20) | `CPI_YOY`, `NFP`, `PMI_MFG`, `POLICY_RATE`, `GDP_QOQ`, `RETAIL_MOM` |
| name / description | jsonb | LocalizedText |
| category | smallint | |
| currency_direction | smallint | `+1` = higher reading strengthens the currency (CPI, RATE, NFP); `−1` = weakens |
| impact | smallint | High / Medium / Low |
| unit | smallint | Percent / Thousands / Index / Absolute |
| **band_minor** | numeric(18,6) | surprise threshold for ±1 — `scoring-spec.md` §4.1 |
| **band_major** | numeric(18,6) | surprise threshold for ±2 |
| **max_age_days** | int | beyond this the factor is unavailable, not stale |

`currency_direction` keeps normalization generic instead of per-indicator special-casing.

Surprise bands live here rather than in code or on the profile because they are **indicator-intrinsic** — a 50k NFP surprise and a 0.1pp CPI surprise are not comparable quantities. Putting them in code would mean a deploy per new indicator, contradicting the data-driven design.

**`market_series`**

| Column | Type | Notes |
|---|---|---|
| id | uuid | |
| code | varchar(30) | `DXY`, `US10Y`, `US10Y_REAL`, `US02Y`, `VIX`, `DE10Y`, `JP10Y` |
| name / description | jsonb | LocalizedText |
| unit | smallint | |
| frequency | smallint | Daily / Weekly / Intraday |
| source | smallint | |
| **max_age_days** | int | staleness gate, default 5 for daily series |

> **Derived series are stored, not computed at scoring time.** Real yield = nominal − breakeven is calculated at *ingestion* and persisted as `US10Y_REAL`. Computing it inside a contributor would violate R1 and make the value unauditable.

---

### 4.3 Fact tables

**`indicator_releases`**

| Column | Type | Notes |
|---|---|---|
| id | uuid | |
| indicator_id | uuid | |
| currency_code | char(3) | **not** `country` — scoring cares about currency. Eurozone CPI is one release for EUR. |
| period | date | which month/quarter the data *describes* |
| actual / forecast / previous | numeric(18,6) | nullable — a calendar entry exists before the number lands |
| revision | int | `0` = initial print, increments on restatement |
| source | smallint | TradingEconomics / FRED / ECB / FED / Manual |
| source_ref | varchar(200) | external id or URL — audit trail |
| released_at | timestamptz | |
| imported_at | timestamptz | |

- Unique index `(indicator_id, currency_code, period, revision)` — prevents double-ingestion, the single most common data bug in this class of app.
- Index `(currency_code, released_at DESC)`.
- "Latest release" = highest `revision` within the latest `period`.
- `numeric`, never `float`. Comparing interest rates in floating point will bite you.

**`series_observations`**

| Column | Type |
|---|---|
| id | uuid |
| series_id | uuid |
| observed_at | timestamptz |
| value | numeric(18,6) |
| source | smallint |

- Unique `(series_id, observed_at)`; index `(series_id, observed_at DESC)`.
- This table grows fastest. Candidate for monthly partitioning later; not needed at MVP.

**`scoring_profiles`**

| Column | Type | Notes |
|---|---|---|
| id | uuid | |
| name | varchar(80) | `Forex Default` |
| description | jsonb | LocalizedText |
| version | int | |
| market | smallint | |
| is_active | bool | |
| bullish_threshold | numeric(5,2) | default 65 |
| bearish_threshold | numeric(5,2) | default 35 |
| min_coverage | numeric(4,3) | default 0.600 — see §5.4 |
| created_at | timestamptz | |

- Unique `(market, version)`.
- Partial unique index `(market) WHERE is_active` — exactly one active profile per market, enforced by the database rather than by hope.
- **R3**: once a profile has produced an `AssetScore`, it is frozen. Tuning = insert version N+1, flip `is_active`. Enforced application-side, guarded by a DB trigger.

**`profile_weights`**

| Column | Type |
|---|---|
| id | uuid |
| profile_id | uuid |
| factor_code | varchar(20) |
| weight | numeric(5,2) |
| **polarity** | smallint (+1 / −1) |
| is_enabled | bool |

Unique `(profile_id, factor_code)`.

`polarity` exists because the currency-exposure abstraction **inverts the wrong way for equity indices** — strong US GDP is bullish for USD *and* bullish for NASDAQ, and no pure currency mapping gets both right. See `scoring-spec.md` §5.2. Forex and Metals profiles use `+1` throughout; the Index profile is where it earns its keep.

> **The weight rows *are* the contributor selection.** A profile with no enabled row for `GDP` simply does not run `GDPContributor`. This unifies decisions #7 and #8 — there is no second configuration surface for "which contributors participate."

**`asset_scores`** (append-only)

| Column | Type | Notes |
|---|---|---|
| id | uuid | |
| asset_id | uuid | |
| score | numeric(5,2) | 0–100 |
| bias | smallint | Bullish / Neutral / Bearish |
| coverage | numeric(4,3) | participating weight ÷ total profile weight |
| is_sufficient | bool | `coverage >= profile.min_coverage` |
| scoring_profile_id | uuid | |
| profile_version | int | denormalized snapshot |
| engine_version | varchar(20) | |
| data_as_of | timestamptz | newest input included |
| calculated_at | timestamptz | |
| calculation_duration_ms | int | profiling (#9) |

Index `(asset_id, calculated_at DESC)`.

`data_as_of` ≠ `calculated_at`: if the job runs hourly but no new release landed, the score is fresh while the *data* is three days old. Users trading the US session overnight from UTC+8 need to know which. The dashboard's "Last Updated" shows `data_as_of`.

**`asset_factor_scores`** (append-only)

| Column | Type | Notes |
|---|---|---|
| id | uuid | |
| asset_score_id | uuid | |
| factor_code | varchar(20) | **denormalized on purpose** — immutable audit record |
| raw_value | numeric(18,6) | what the data actually said (R4) |
| normalized_score | smallint | **−2 … +2 → the heatmap cell** |
| weight | numeric(5,2) | from the profile |
| contribution | numeric(6,2) | **weighted, in score points → the detail-page row** |
| explanation_mn | text | |
| explanation_en | text | |

`factor_code` is a string, not an FK, precisely so that renaming or retiring a factor cannot alter a historical explanation.

> **Spec discrepancy worth resolving now:** your heatmap shows `+2 / −1 / 0` and your detail page shows `+18 / −7`. Those are two different quantities — a normalized signal and a weighted contribution. Both are stored, computed in the same pass. If only one were stored the other page would reverse-engineer it and drift.

---

## 5. Scoring engine

### 5.1 Composition

```
IScoringStrategyResolver
        │  (by asset.Market)
        ▼
IScoringStrategy
        │
        ▼
MacroScoringStrategy ──── loads active ScoringProfile
        │
        ├─ IScoreContributor  "RATE"      InterestRateContributor
        ├─ IScoreContributor  "CPI"       InflationContributor
        ├─ IScoreContributor  "GDP"       GDPContributor
        ├─ IScoreContributor  "PMI"       PMIContributor
        ├─ IScoreContributor  "NFP"       EmploymentContributor
        ├─ IScoreContributor  "RETAIL"    RetailSalesContributor
        ├─ IScoreContributor  "DXY"       DollarStrengthContributor
        ├─ IScoreContributor  "YIELD"     YieldContributor
        └─ IScoreContributor  "SENTIMENT" SentimentContributor
```

Contributors resolve from a keyed registry `IReadOnlyDictionary<string, IScoreContributor>` built at startup by assembly scan.

**One concrete strategy in MVP.** With weights and contributor selection both in the database, Gold vs. Forex is a *data* difference, not a code difference — `MacroScoringStrategy` handles both. `IScoringStrategy` is retained as the extension seam for a future market that genuinely aggregates differently (Crypto may need on-chain/flow inputs that don't fit the release/series model). Shipping one implementation now and adding `CryptoScoringStrategy` when it's actually justified is cheaper than four near-identical classes.

### 5.2 Contract sketch

```
ScoringContext
    Asset                       (incl. currency exposures)
    ScoringProfile              (incl. enabled weights)
    LatestReleases              (factorCode, currency) → IndicatorRelease
    SeriesWindows               seriesCode → ordered SeriesObservation[]
    AsOfUtc

IScoreContributor
    string FactorCode
    bool   CanEvaluate(ScoringContext)          // false when required data is absent
    FactorContribution Evaluate(ScoringContext)

FactorContribution
    FactorCode, RawValue, NormalizedScore (−2..+2),
    Weight, Contribution, ExplanationMn, ExplanationEn
```

**One contributor emits one factor row**, even for a pair. `InterestRateContributor` on EURUSD computes the *differential* (EUR side minus USD side, via `asset_currency_exposures`) and emits a single `RATE` row — matching one heatmap cell and one detail-page row.

Data loading happens **once**, in `ScoringDataLoader`, before any contributor runs. This satisfies R1 and eliminates N+1 queries in the same stroke.

### 5.3 Normalization

Three shared normalizers in `Scoring/Normalization/`, all deterministic, all integer output in `[−2, +2]`:

| Normalizer | Input | Used by |
|---|---|---|
| `SurpriseNormalizer` | `(actual − forecast)` scaled by trailing surprise dispersion | CPI, NFP, GDP, PMI, RETAIL |
| `TrendNormalizer` | `actual` vs `previous` plus n-period direction | RATE, policy path |
| `PercentileNormalizer` | percentile rank over a trailing window of observations | DXY, YIELD, SENTIMENT |

Thresholds live in code for v1 and are documented in `scoring-spec.md`, pinned by `engine_version`. Moving thresholds into the database is a v2 option; doing it now would add a configuration surface with no consumer.

### 5.4 Aggregation math (explicit, because it must be reproducible)

```
participating = profile weights that are enabled AND whose contributor could evaluate

weightedSum   = Σ ( normalized_i × weight_i )          normalized ∈ [−2, +2]
maxAbs        = Σ ( 2 × weight_i )                     over participating only
contribution_i= normalized_i × weight_i × (50 / maxAbs)    → score points
score         = 50 + Σ contribution_i                   → 0..100
coverage      = Σ participating weight ÷ Σ all enabled weight
bias          = score ≥ bullish_threshold → Bullish
                score ≤ bearish_threshold → Bearish
                else Neutral
```

Two consequences worth stating on the detail page:

1. **Neutral baseline is 50.** The UI should render a `Baseline 50` row so the arithmetic visibly closes: `50 + 41 = 91`. Your example figures (`18+10+6+8−4−7+12+8 = 51`) were illustrative rather than arithmetic; this model makes them add up.
2. **`coverage` guards the ranking.** Because `maxAbs` counts only participating factors, an asset with two of eight factors present can post a confident-looking 88. Assets below `min_coverage` are flagged `is_sufficient = false` and excluded from Top Setups (still visible on their own detail page, with a "insufficient data" notice). Without this, the dashboard's headline ranking is quietly wrong whenever a feed lags. **This is an addition beyond the stated 12 decisions — flagged for your approval.**

---

## 6. Read model — indexed SQL now, materialized views later

**Decision: no materialized views in the MVP.** At ~10 assets × 8 factors ≈ 80 rows, an indexed query is sub-millisecond and an MV would add a staleness surface and refresh coordination for zero measurable gain.

The requirement is that introducing MVs later must not change the API contract. Three rules achieve that:

### R5 — Read queries live behind named read-model classes

```
Infrastructure\Database\ReadModel\
    LatestAssetScoresQuery.cs     → IReadOnlyList<TopSetupItem>
    HeatmapQuery.cs               → HeatmapProjection
    AssetDetailQuery.cs           → AssetDetailProjection
```

Handlers depend on these, never on ad-hoc LINQ against `DbContext`. Swapping the body from a join to `SELECT * FROM mv_heatmap_latest` touches one file each and no contract.

### R6 — Shape the query today exactly as the MV would materialize it

Both the current query and the future MV return **long format**: `(asset_id, symbol, market, factor_code, normalized_score, contribution, data_as_of)`. Pivoting into `HeatmapRow` happens in the API projection, not in SQL.

Postgres cannot pivot a dynamic column set, and the factor list *will* change. Building the pivot in the projection layer now means the MV drops in underneath without disturbing anything above it.

### R7 — Staleness semantics are already in the contract

Every read response carries `dataAsOf` and `calculatedAt`. Today they are exact; under an MV they become "as of last refresh." Because clients already consume them, MV-induced lag is expressible without a contract change — which is the actual thing that makes MVs a breaking change if you defer these fields.

### Supporting indexes (MVP)

```
asset_scores (asset_id, calculated_at DESC)              -- latest per asset, history
asset_scores (calculated_at DESC) WHERE is_sufficient    -- top setups ranking
asset_factor_scores (asset_score_id)                     -- detail + heatmap fan-out
indicator_releases (currency_code, released_at DESC)
series_observations (series_id, observed_at DESC)
```

**When to revisit:** roughly 200+ assets, or when the dashboard renders historical matrices rather than a single latest snapshot. At that point the MVs need a unique index each — without one, `REFRESH MATERIALIZED VIEW CONCURRENTLY` is unavailable and every refresh takes an `ACCESS EXCLUSIVE` lock that blocks the dashboard mid-read. Recording that here so it isn't rediscovered under load.

---

## 6.5 Ingestion scheduling — per-source cadence (C2)

**Decision: one schedule row per provider-backed source, not one nightly job.**

A single nightly job is the simple answer and it is wrong for the same reason a
single `MaxAgeDays` was wrong in C3a: sources do not share a rhythm. GDP prints
quarterly, the Fed funds target republishes every business day, and DTWEXBGS is
observed daily but *published* weekly. A nightly job either polls the quarterly
series 90 times for nothing or surfaces the daily one up to 24 hours late.

### Three numbers, three meanings

Collapsing these is the mistake the design exists to prevent.

| | Meaning | Source |
|---|---|---|
| `Cadence` | How often the provider **publishes** | `SeedData.CadenceFor` |
| `CheckInterval` | How fast we want to **notice** | `SyncCadencePolicy.CheckInterval` |
| `OverdueAfter` | How long silence is **tolerable** | `SyncCadencePolicy.OverdueAfter` |

The check interval is always far shorter than the cadence — FRED does not publish
an exact release instant, so noticing a monthly print within hours means asking
twice a day. Cadence sets patience, not polling frequency.

| Cadence | Check every | Overdue after | Sources |
|---|---|---|---|
| Daily | 6h | 4d | `US10Y_REAL`, `POLICY_RATE` |
| Weekly | 12h | 10d | `DXY` |
| Monthly | 12h | 45d | `CPI_YOY`, `NFP`, `RETAIL_MOM`, `PMI_MFG` |
| Quarterly | 24h | 120d | `GDP_QOQ` |

> `POLICY_RATE` is resampled to month-end for scoring (`LevelMonthly`) but polled
> **daily**, because cadence follows the source, not the transform. `DXY` is the
> mirror case. Both are pinned by tests.

### Where the state lives

`sync_schedules` is a separate table, not columns on `indicators` / `market_series`.
Those are reference data that barely change after seeding; a schedule row is
rewritten on every poll. Mixing them would dirty the catalogue dozens of times a
day for reasons unrelated to the catalogue.

`LastSuccessAt` and `LastChangeAt` are deliberately distinct. A monthly source
answers successfully sixty times between prints — only the gap since the last
**change** says whether a feed has gone quiet.

### The tick

```
claim due rows (push NextDueAt forward BEFORE the network call)
  └─ poll each source on its own cadence
       success → failures = 0, NextDueAt = now + CheckInterval
       change  → LastChangeAt = now
       failure → failures++, NextDueAt = now + min(5min·2^(n-1), CheckInterval)
  └─ if anything changed → recalculate ONCE
```

Claiming before the call means a process that dies mid-tick costs one interval
rather than retrying the same source on every restart. Backoff is capped at the
normal interval so a recovered source returns to its ordinary rhythm instead of
serving out a long exponential.

### A timeout is not a shutdown

The failure filter was `catch (Exception ex) when (ex is not
OperationCanceledException)` — reasonable-looking and wrong, because
`HttpClient` reports its OWN request timeout as a `TaskCanceledException`, which
derives from `OperationCanceledException`. A slow provider therefore escaped the
catch entirely and took the whole tick with it: no failure counted, no error
stored, no backoff applied, and every source ordered after it left unpolled.

The damage is that the schedule row still reads healthy — `consecutive_failures
= 0`, `last_error` null — while `last_success_at` quietly ages. Gold's daily
trend sat three days stale behind a green-looking row, and `/admin/sync/status`
had nothing to report.

`SyncRunner.IsShutdown(ex, ct)` separates them by the token: on shutdown it is
cancelled, on a request timeout it is not. Pinned by
`SyncFailureClassificationTests`.

### Publication instants the cadence has to clear

The ECB computes its reference rates at 14:15 CET and publishes around 16:00,
i.e. **~14:00 UTC in summer**. A tick at 13:31 UTC returns yesterday's rate,
succeeds, and pushes `NextDueAt` six hours out — so today's close does not land
until the evening even though nothing failed. The six-hour daily interval always
catches it the same day; the lesson is only that "synced successfully" and "has
today's print" are different statements, and the freshness dot must be read
against the source's publication clock rather than the wall clock.

The sidebar's dot follows from that: thresholds are 36 hours to amber and 96 to
red, not the original 60 minutes and 24 hours. Releases are stamped at period
end (midnight), so under the old thresholds the dot could only be green inside
the first hour of the UTC day and was amber the rest of the time regardless of
health. 96 hours because on a Monday morning Friday's close IS the newest close
that exists, and calling correct data stale trains the reader to ignore the
indicator. The version beside it now comes from `GET /meta`; it was a hardcoded
`1.0.0` left over from the mock era while the engine had shipped 2.2.0 — the one
number on screen whose entire job is to say which rules produced these figures.

**At most one recalculation per tick.** Scoring reads the whole universe in a
fixed number of queries, so running it once after five sources landed costs the
same as running it after one — and running it five times would write five
near-identical score rows.

### Concurrency

Ticks are serialised by a Postgres **advisory lock** (`pg_try_advisory_lock`),
taken at the start of a tick and released in a `finally`. A tick that cannot take
the lock returns immediately rather than queueing.

This was not the original design. C2 shipped with claiming alone and a note that
it was "the cheap half of a lock" — C3b then produced the collision the note
predicted: the background worker and a manual `force=true` run overlapped, both
fetched all 21 sources, and the second violated the unique index on
`indicator_releases` after the first had inserted. Claiming stops a *later* tick
from re-picking a source; it does nothing about a tick already in flight, and
`force` skips the due check entirely.

Session-level rather than transaction-level: a tick makes minutes of HTTP calls,
and holding a transaction open across them would pin a connection and block
vacuum. Cluster-wide, so it covers multiple instances as well as one.

### Known limits
- **No release-time knowledge.** FRED stamps a period, not a publication instant,
  so this polls rather than subscribes. A provider that published a calendar
  would let the check interval collapse to a scheduled wake-up.
- `Scheduler:Enabled=false` turns the worker off entirely; `POST /admin/sync/run`
  still works, which is how the manual and scheduled paths are kept identical.

---

## 6.6 International data sources (C3b)

**Decision: three multilateral providers, not seven national statistics agencies.**

Seven agencies (ONS, StatCan, ABS, Stats NZ, SNB, e-Stat, ECB) would have meant
seven formats, seven auth schemes and seven things to keep working. BIS,
Eurostat and the OECD each carry many countries in one dataflow.

### What each provider actually supplies

| Factor | Weight | Provider | Currencies |
|---|---|---|---|
| `RATE` | 31 | **BIS** `WS_CBPOL` | EUR, GBP, JPY, AUD, CHF, CAD, NZD |
| `CPI` | 17 | **Eurostat** `prc_hicp_minr` | EUR, CHF |
| `CPI` | 17 | **OECD** `DSD_PRICES@DF_PRICES_ALL` | GBP, AUD, CAD, NZD |

One BIS dataflow made the heaviest factor in the Forex profile real for all
seven currencies at once. CPI needs two providers only because neither is
current for all six.

### Dead ends, each verified against the live API before any code was written

| Candidate | Why it was rejected |
|---|---|
| ECB `ICP` | Discontinued February 2026 (methodology change) |
| Eurostat `prc_hicp_manr` | Archived; series ends 2025-12 |
| OECD `DF_QNA` (GDP) | Ends 2024-Q1 for every area needed |
| OECD CPI for JPY | Ends **2021-06** |
| OECD CPI for EUR / CHF | Ends 2025-12 — the reason Eurostat carries those two |

Checking first is the whole lesson of C3a repeated: three integrations that look
obvious from the documentation are dead in the data.

### Labour: the unemployment rate, not payrolls

| Currency | Provider | Key |
|---|---|---|
| EUR, CHF | Eurostat `une_rt_m` | `unemployment:EA21`, `unemployment:CH` |
| GBP, JPY, AUD, CAD, USD | OECD `DSD_LFS@DF_IALFS_UNE_M` | `unemployment:GBR` … |

**USD moved off payrolls.** Payrolls carry their signal in the surprise against
consensus, which no free provider publishes — the same wall that forced engine
v2.0.0. Scoring USD on payrolls while every other currency scored on the
unemployment rate would also compare two different statistics across a pair. NFP
stays in the catalogue and on the calendar; it is not a scoring source.

Japan is current in the OECD labour dataset even though its OECD CPI died in
2021, which is why this integration is the single largest gain for USDJPY.

NZD is absent: New Zealand publishes labour data quarterly only, and a quarterly
series cannot reach the 12 readings the level component needs inside the 500-day
load window — the same structural objection as GDP.

### Deliberate gaps

- **JPY CPI** — no free current source; e-Stat requires a registered key.
- **NZD labour** — quarterly only.
- **GDP, PMI, retail** — for all seven. PMI is licensed everywhere, exactly as it
  is for USD.

### Two systemic fixes this phase forced

**Releases are stamped at the period END.** Providers give a period, never a
publication instant. Stamping the period *start* back-dates a monthly reading by
a month and a quarterly one by a quarter — enough that NZD's CPI read as four
months old while being three weeks old, and enough that every unemployment
reading would have arrived already expired. A reading covering June cannot have
been published before 30 June, so the period end is both closer to the truth and
never optimistic.

**Seed reference data is reconciled on every startup.** `SeedReferenceAsync`
returns early when the database is populated, so changes to staleness windows,
bands and display names never reached an existing instance. C3b raised CPI's
`MaxAgeDays` from 75 to 130 and the change silently did not land — the symptom
looked like a threshold that was too tight rather than one that was never
applied. Reference data is configuration and must reach existing rows; scores
snapshot their own inputs (R4), so this can never rewrite history.

### One indicator per factor per currency

Several indicators may feed one factor — that is the point of the `FactorCode`
namespace. But two indicators feeding one factor for the *same currency* makes
the loader's choice arbitrary: it picks a single release per (factor, currency),
and with equal periods the tiebreak between two different indicators is
undefined. USD carried exactly this collision when payrolls and the unemployment
rate both fed LABOUR.

Two consequences: the fixture supersede-delete is now scoped to the **factor**
rather than the indicator, and a test asserts the seed mappings contain no such
collision.

These keep their fixtures. Deletion of superseded rows is scoped to the exact
(indicator, currency) being synced, which is what allows a currency to be partly
real rather than forcing the whole currency to move at once.

### Provenance became a fraction

`IsFullyReal` alone stopped being answerable. After C3b the euro's policy rate and
CPI are genuine while its growth and sentiment factors are fixtures — a
currency-level flag would have reported EUR as fully real on the strength of two
factors out of eight.

`ProvenanceQuery` now measures the **share of an asset's profile weight** backed
by provider data, per (currency, factor), and the badge shows the percentage:

```
DXY / XAUUSD / NASDAQ   100%   fully real
six FX pairs             60%   RATE 31 + CPI 17 + DXY 7 + YIELD 5
USDJPY                   43%   no CPI — the JPY gap, visible rather than hidden
```

A factor counts only when *every* currency the asset is exposed to has it from a
provider: a differential computed from one real and one synthetic reading is not
a real number.

### Schema

`IndicatorSource` — one row per (indicator, currency) carrying provider, series
id, transform and cadence. A row rather than a column on `Indicator` because the
answer is per-currency: CPI comes from three different providers depending on who
is asking. Adding a currency is now a seed row, not a code change.

`IReleaseProvider` is deliberately one method wide. FRED, BIS, Eurostat and the
OECD disagree about formats, key encodings and which statistics they carry;
anything richer would be a lowest common denominator that fits none of them.

---

## 6.7 Scoring profile v2 — five factors

**Decision: retire every factor that could not be scored honestly.**

v1 weighted nine factors. Four are gone — not because they do not matter to a
trader, but because the model could not measure them:

| Retired | Why it could not be scored |
|---|---|
| **GDP** | Quarterly, so it can never reach the 12 readings the level component needs inside the 500-day load window. Direction-only, capped at ±1, and three months stale by construction. |
| **PMI** | ISM and S&P Global are licensed. The USD figure was a regional Fed proxy on a 0-centred scale; no free equivalent exists for the other six currencies. |
| **RETAIL** | Never sourced beyond USD. A factor present on one side of a pair cannot form a differential. |
| **COT** | Weight was already zero. The row added a heatmap column and nothing else. |
| **NFP** | Its signal is the surprise against consensus, which no free provider publishes. Replaced by `LABOUR` — the harmonised unemployment rate, comparable across countries. |

All five keep their catalogue entries: historical factor rows are stamped with
those codes and rule R2 forbids rewriting them. A retired factor is inert, never
deleted, and the heatmap now takes its columns from the **active profiles**
rather than the catalogue so retired ones do not occupy empty columns.

### The counterintuitive result

Removing four factors made the model **more** real, not less:

```
                     before v2          after v2
coverage             0.910 (best)       1.000 (every asset)
fully real assets    3 of 10            7 of 10
worst real share     0.57 (USDJPY)      0.76 (USDJPY)
```

The retired factors were precisely the ones still running on fixtures. The model
was not measuring growth and sentiment — it was measuring seed data and calling
the result 91% covered.

### Weights

| | RATE | CPI | LABOUR | DXY | YIELD |
|---|---|---|---|---|---|
| Forex | 34 | 24 | 21 | 13 | 8 |
| Metals | 26 | 14 | — | 30 | 30 |
| DollarIndex | 40 | 25 | 25 | — | 10 |
| Indices | 34 (−1) | 14 (−1) | 9 (+1) | 8 (−1) | 35 (−1) |

Weights keep v1's relative judgement, renormalised. The one deliberate deviation
is DollarIndex's RATE: a straight renormalisation gave 45, and with four factors
a score that is nearly half one input stops being a multi-factor reading.

### Inflation is scored against the mandate (engine v2.1.0)

The substantive change. v2.0.0 asked "is this inflation print high for this
country" — an own-history percentile. v2.1.0 asks "does the central bank still
have work to do":

```
gap        = CPI − target
level      = gap >  tolerance → +1   (above target, tightening bias)
             gap < −tolerance → −1   (below target, easing bias)
direction  = is |gap| widening or narrowing
n          = clamp(level + direction, −2, +2)
```

Above target is positive for the currency, because the bank is pushed toward
tightening. Direction is measured on the **gap**, not the raw change: inflation
rising from 1.0 to 1.5 against a 2% target is an undershoot closing, the opposite
of rising from 2.5 to 3.0.

The label carries the reasoning:

```
before   2.9% · 81st percentile of history (prev. 2.8%)
after    2.9% · 0.9pp above target (2.0%), diverging
```

Targets live in `currency_policies` — published mandates, seeded as
configuration, tolerance being half the official band where one exists and 0.5pp
otherwise. More objective than a percentile, not less: a percentile shifts as
history accumulates, a mandate does not.

### Real policy rate is context, not a factor

Nominal minus inflation is what a macro desk quotes, and it is displayed — but it
is **not weighted**. With RATE and CPI both in the profile, the real rate is a
linear combination of the two: it adds no independent information to the
aggregate and would only count inflation twice with opposite signs, partially
cancelling it. `TargetGapNormalizer.RealRate` computes it for display.

### Every factor records both sides

A pair's factor score is a **differential** — `(base − quote) / 2` — but the cell
only ever showed the base currency's raw value. A reader saw "6.3%" beside "−1"
and could not reconcile them, which is the one thing the product promises.

`asset_factor_scores.readings` now stores one entry per currency: its own
normalized score, raw value and label. jsonb rather than a child table — the list
is one or two entries, it is always read with its parent row, and nothing queries
inside it.

The UI writes the arithmetic out for both shapes:

```
PAIR BREAKDOWN
GBP  base   4.9% · 84th percentile of 57 readings   −1
USD  quote  4.2% · 64th percentile of 58 readings   +1
            (−1 − +1) ÷ 2                            −1

READING
USD         119.70 · 37th percentile of 1Y          −1
            −1 × exposure (−1)                      +1
```

The single-reading form needs the formula as much as the pair does: a USD-scoped
factor on a pair where the dollar is the quote currency flips sign, so the reading
shows −1 while the row shows +1.

> **A boundary lesson.** Adding the field turned the asset page into a 500 for
> every symbol whose response was still warm in Next's 60-second cache — the body
> predated the field the types declared as required. `apiAsset` now normalises at
> the boundary. A type is a compile-time claim about the *current* API; only the
> boundary can make it true at runtime.

### Shipping a new profile version

`SeedData.ProfileVersion` is the whole ceremony. Reconciliation inserts the new
version, deactivates the previous one, and never edits a used profile (rule R3) —
so every score already written keeps pointing at the profile that produced it and
stays reproducible. No migration, no manual SQL.

---

## 6.8 COT positioning (C4) — profile v3

The first non-macro factor. CFTC legacy futures-only report via the public
Socrata API (`publicreporting.cftc.gov`, dataset `6dca-aqww`), free, no key.
Value: net non-commercial positioning (longs − shorts) in thousands of
contracts, weekly, all eight currencies — USD through the ICE dollar index
contract, where net-long specs are long the dollar itself.

Contract names are matched EXACTLY. The probe that preceded the code caught
why: the CFTC renames contracts and leaves the old name serving frozen data —
`U.S. DOLLAR INDEX - ICE FUTURES U.S.` stopped at 2022-02-01 while the same
contract lives on as `USD INDEX - ICE FUTURES U.S.`. A prefix match would have
scored USD on four-year-old positioning without a single error being raised.

Scoring reuses what existed: `PositioningContributor` (built in v1, idle since
v2 retired the factor for having no source) normalizes each currency against
its own history — contract counts are not comparable across markets and do not
need to be. Profile v3 gives COT weight 10 in Forex and DollarIndex, junior to
every macro factor deliberately: positioning is an echo of the story rates and
inflation tell, and it whipsaws weekly. Metals gets no COT row (the currency
differential reduces to the USD leg there, which DXY already carries) and
Indices would need the equity contract's own positioning, which the engine does
not model.

**Asset-level contracts (profile v4).** For gold and the Nasdaq the instrument
the specs bet on is the asset itself, so XAUUSD reads the COMEX gold contract
and NASDAQ the CME mini, stored under the ASSET's symbol as the currency key
(the `currency_code` columns widened to 12 chars for it — they stopped being
currency columns). `PositioningContributor` reads the symbol first and only
falls back to the currency differential; routing gold through the USD leg
would have double-counted DXY under a gold label. The probe caught a second
rename corpse here: "E-MINI NASDAQ 100 STOCK INDEX" froze in 1999; the live
contract is "NASDAQ MINI".

The factor has its own drill-down screen, `/cot` (`GET /api/v1/cot`, public):
one card per code — currencies and instruments mixed, as the report itself
mixes them — with net positioning, week-over-week change, a 52-week sparkline
around the zero line, and the 5-year percentile. Cards are ranked by
percentile, deliberately not by net: contract counts sit on per-market scales
(EUR open interest dwarfs NZD's), so a shared axis would rank market size and
call it positioning. The badge is LevelTrendNormalizer's own output over the
loader's exact window — not a lookalike. The first version banded a raw
3-year percentile instead, and gold showed −1 on the board while the heatmap
scored +1 from the same rows; `CotMathTests` now pins both the function and
the window. Percentiles at or beyond 90/10 are flagged as crowded.

Each card links to `/cot/{code}` (`GET /api/v1/cot/{code}`): the full five-year
history as a chart around the zero line with 1Y/3Y/5Y range switching done
client-side — all ranges slice the one payload, so a narrower view can never
recompute against different data — plus week-over-week change, the window's
high and low with their dates, and the same percentile and badge as the card
that opened it, computed by the same code path.

**Both legs, not just the net (`cot_reports`).** A net of −12.4K is the same
number whether nobody is positioned or both sides are heavily committed against
each other, and that difference is most of what a COT chart is read for. The
raw non-commercial longs and shorts are therefore stored in CONTRACTS in their
own table, keyed `(code, report_date)` unique — no revision component, because
the CFTC restates a week by republishing it under the same as-of Tuesday, so a
restatement must overwrite rather than accumulate.

Deliberately NOT two nullable columns on `indicator_releases`: that table is
generic over every provider and carries exactly one number per period, and
provider-specific columns there would be null for ninety-odd percent of its
rows while tempting the scoring loader into reading them. The engine's input
stays one column wide, and `cot_reports` is a display enrichment nothing scores.

`SyncCotReportsHandler` runs from inside `SyncRunner.PollIndicatorAsync`, so the
legs refresh on the same weekly tick as the net with no second schedule. It
filters by provider and factor rather than by indicator code, which keeps the
runner ignorant of which indicator happens to be a COT one; markets come from
the same seeded `IndicatorSource` rows the release path uses, so a renamed
contract stays a one-line seed change and the two tables cannot end up
describing different contracts. An empty fetch leaves stored rows alone — the
same rule the release sync follows, for the same reason.

The detail page renders the pair the way every COT tool does: stacked long/short
bars on a contracts axis with the long share as a stepped line on a 0–100 axis
and a dashed 50% reference. The dual axis is the one place the chart can
mislead, and the caption says so outright — the 50% line does not cut the bars
in half; bar height is how much is committed at all, the line is which way.
Under it, a weekly table (`CotWeekMath`, pure): both legs, week-on-week deltas,
both shares, net in contracts, and the share move in PERCENTAGE POINTS, defined
as the difference of the two shares AS DISPLAYED so a reader subtracting one row
from the next gets the printed number. `CotWeekMathTests` pins every column
against four published April-2025 NASDAQ reports. Shares are null, never 50,
when nothing is open: a fabricated midpoint would sit on the neutral line as if
it were a reading. One range control drives both charts and the table, because
three independent ones would let a reader compare a five-year chart against a
one-year table and conclude the data disagrees.

A caveat the ingest exposed: GBP, NZD, USD and NASDAQ have leg history only from
2022-02-08, when the CFTC's rename event created their current market names.
Their "five-year" window is really 4.5 years. This is not new — the net series
reads the same names — but it is now visible in the row count.

The rollout also surfaced a pre-existing staleness bug worth recording: DXY's
`MaxAgeDays` was 10, but the Fed's H.10 ships weekly with data through the
prior Friday, so the newest observation is routinely 10.3+ days old on Sunday
nights — the factor silently voided for all of forex and metals (coverage
1.00 → 0.885) with nothing pointing at it. A weekly release needs two full
publication cycles of tolerance; it is now 14.

## 6.9 Price trend (profile v5)

The first Technical-category factor: EdgeFinder's published construction — a
3-day SMA against a 14-day SMA carries ±2, and a disagreeing 14-day slope
pulls one step back toward zero (`PriceTrendNormalizer`, pure, fixture-tested).
±2 therefore means aligned momentum, ±1 conflicted. This is a description of
the recent path, not a forecast; the no-prediction rule bars claims about where
price goes next, not statements about where it has been.

Closes are stored as daily TREND releases keyed by ASSET symbol (the
asset-level pattern COT established). Sources, both probe-verified 2026-08-10:

- **ECB daily reference rates** (`EcbClient`, EXR dataflow, no key) for the
  seven pairs. Euro-quoted, so non-euro pairs are built by the new `Ratio`
  transform: USDJPY = (JPY/EUR)/(USD/EUR). FRED was rejected for this job by
  the probe — every DEX* pair rides the H.10's weekly cycle, up to ten days
  stale, fatal for a 3-day average.
- **FRED `NASDAQ100`** for the index, genuinely daily.

Gold (profile v6) reads **GLD, a labelled proxy**, through Alpha Vantage's
`TIME_SERIES_DAILY`. No free provider carries spot gold history: FRED's LBMA
series were withdrawn, the ECB's EXR has no XAU among its 43 daily currencies,
Alpha Vantage itself rejects XAU in both FX directions and stops its commodity
coverage at copper, Stooq now sits behind a proof-of-work wall, and
gold-api.com (used for a single day) serves live spot with no open history.

The proxy was measured, not assumed — 100 shared sessions against COMEX
futures: **14-day SMA levels correlate at 0.9999**, the GLD/futures ratio holds
a 0.535% coefficient of variation, and the merely-0.88 daily-return correlation
is a snapshot-time artefact (lag-1 correlation −0.09), so it averages out inside
any multi-day window. GLD prints roughly a tenth of spot, which is why
`/api/v1/trend` returns a `source` string for every asset and both surfaces show
it — the Fed-broad dollar index taught that an unexplained number reads as
broken data.

Two operational notes. `outputsize=full` became a premium feature, so each fetch
returns 100 sessions; the store keeps everything, so the detail chart's year
fills in as daily syncing runs. And the migration `PurgeGoldApiTrendCloses` was
required rather than optional: one surviving 4,300-scale spot row inside a
400-scale GLD series would have moved the 3-day average tenfold, and the normal
supersede path only clears Manual rows.

Only DXY still has no TREND row: the Fed broad index is the weekly H.10 problem.
Weight 12 in Forex and Indices — the largest non-macro weight, still junior to
every macro pillar: macro says where price should go, trend reports where it
is going, and when they disagree the score leans macro because that
disagreement is the setup this product exists to surface.

The factor has its own drill-down, mirroring COT's: `/trend` (`GET
/api/v1/trend`) is a card grid ranked by trend strength, and each card opens
`/trend/{symbol}` — price with BOTH moving averages drawn, 1M/3M/1Y ranges
sliced client-side from one payload. The SMA series are computed server-side
(`TrendMath`, pinned to the normalizer's windows by test): the crossover the
chart shows must be the crossover the score came from, and two implementations
of a rolling mean is one more than can stay equal.

## 6.10 Seasonality — displayed, never scored

`/seasonality` (`GET /api/v1/seasonality`, `/{symbol}`) shows each calendar
month's average return per asset. It is the first feature deliberately built
**outside** the scoring engine.

**Why it is not a factor.** "Past Mays were weak" is a historical fact; "the
next May will be weak" is a forecast, and weighting a calendar position into a
score asserts the second. Trend survives the same test because it describes
where price is now; seasonality cannot. `FactorCodes.Season` exists so the
monthly closes ride the normal ingestion, scheduling and provenance machinery,
and two tests keep it out of scoring: no profile may weight it, and no
contributor may implement it.

**The measurement backs the principle.** Across ten assets and twelve months —
120 asset-months, 247 to 360 monthly returns each — only **6** hold their
direction in 70% of years. Gold and five of the seven pairs have none at all.

**What the industry chart hides.** The standard presentation plots a ten-year
average alone. Gold's March is +2.37% on that window and +0.55% over 21 years
with an 8/21 hit rate — the pattern is an artefact of where the count started.
So the bar is the FULL history, the ten-year figure is a marker on top of it,
and the gap between them is the reliability signal. Bars are coloured only when
the direction actually held; the hit rate carries its denominator ("8/21", not
"38%") so the reader can see how many chances the pattern had; and the standard
deviation sits beside the mean, because monthly returns scatter 3–6% around
seasonal averages of 0–3%.

**Data.** Month-end closes back thirty years where the providers have them:
ECB monthly reference rates to 1999 (331 months, `Ratio` for crosses), Alpha
Vantage's monthly series to 2004 for GLD (its free tier returns everything,
unlike the daily one), FRED with `LevelMonthly` for the Nasdaq and DXY. DXY
appears here despite having no daily TREND row — the weekly H.10 publication
is fatal to a 3-day average and irrelevant to a month-end one.

This also widened `SyncReleases`: monthly and quarterly sources now reach back
thirty years rather than eight, since twelve rows a year is nearly free and a
hit rate over eight occurrences is barely a statistic.

## 6.10b Profile v7 — GDP returns, CLAIMS arrives

Two additions, chosen for opposite reasons: the slowest input in the model and
the fastest.

### GDP, on all eight currencies

`OECD.SDD.NAD,DSD_NAMAIN1@DF_QNA_EXPENDITURE_GROWTH_OECD` carries quarterly
seasonally-adjusted GDP (B1GQ, chain-linked volume, transformation G1) for every
economy the model scores. USD stays on FRED's GDPC1, the same split CPI uses,
because the BEA publishes weeks ahead of the OECD's copy and both are already
quarter-on-quarter percent.

The euro area is `EA` in this dataflow — not the `EA20` of the confidence
datasets nor the `EA21` of Eurostat's HICP. Three aggregates, three spellings,
one currency; a copied code returns an empty selection that the client reports as
"no records" rather than an error. Probed live 2026-08-14: `EA` read +0.44% for
2026-Q2 where Eurostat's `namq_10_gdp` read +0.4% — an independent publication of
the same number, which is why one provider was enough.

Two objections had kept GDP retired since v2. One is now false:

> "Quarterly, so it can never reach the 12 readings the level component needs
> inside the load window."

That was true of a 500-day window. `HistoryLookbackDays` is 1825 — twenty
quarters. The live explanation confirms it: *"Euro area 0.4% · 60th percentile of
20 readings."* `ProfileV7Tests.Quarterly_gdp_still_reaches_the_level_component`
now asserts it rather than leaving it to be re-derived.

The other objection stands and is priced in: GDP is three months old by
construction, so its weight (8) is junior to every monthly factor.

### CLAIMS — the first USD-scoped release factor

FRED's `IC4WSA`, the four-week moving average of initial jobless claims. Not the
raw weekly `ICSA`: a single state's holiday processing swings that print, and the
level component would rank noise as a turn.

**UsdScoped**, like DXY and YIELD, and that is the whole design. Initial claims
exist for the United States alone, so there is no differential to form; a
currency-scoped CLAIMS would demand a reading for both legs of every pair, find
one, and return null — the factor would silently never score and the only symptom
would be a coverage figure a few points light.

The sign arrives through two independent inversions, which is why it is tested on
both sides of the dollar rather than on one asset: the indicator's
`CurrencyDirection` (−1) turns falling claims into a positive USD reading, and
the asset's own USD exposure decides whether that helps or hurts. Live at the
2026-08-14 rescore, claims at the 1st percentile of 260 weekly readings:

| | DXY | USDJPY | EURUSD | XAUUSD |
|---|---|---|---|---|
| USD exposure | +1 | +1 | −1 | −1 |
| CLAIMS reading | +2 | +2 | −2 | −2 |

Weight is 3–5. Not for staleness — it is the freshest input there is — but
because it is noisy and partly restates what LABOUR already says. It earns its
place by being early, not by being independent.

CLAIMS is a separate factor from LABOUR rather than a second indicator under it:
the loader picks ONE release per (factor, currency), so filing both under LABOUR
would have made a rate and a headcount compete for the USD slot on a tiebreak.

### What v7 does not add

PMI stays retired — ISM and S&P Global are licensed and no free equivalent covers
the other seven. RETAIL stays retired because the OECD's turnover series has no
Australia at all, and a differential with a hole in it is worse than no factor.
The OECD's business-confidence index (BCICP, all eight, monthly) is the obvious
PMI substitute and is deliberately left for its own version rather than bundled
here.

### Three defects the rollout exposed

1. **The test fixture listed contributors by hand.** Production scans the
   assembly; `Fixture.Contributors()` was a literal array. CLAIMS therefore
   scored in the app and not in a single test, and the only symptom was coverage
   a few points below the profile's own weights. The fixture now performs the
   same scan, so the two cannot diverge again.
2. **A unit mismatch a fixture cannot catch.** FRED ships claims as PEOPLE
   (199,000) while the indicator's bands and label are in thousands. The fixture
   said 199 and agreed with itself; only the first live sync disagreed. Fixed
   with `SeriesTransform.Thousands`, a per-observation conversion — a partial one
   would put the level component's own window on two scales.
3. **`+199K` for a level.** The Thousands unit prints an explicit sign because
   COT's net and NFP's change are genuinely signed. A count is not, and "+199K"
   beside a level reads as "claims rose by 199 thousand" — a different and much
   worse statement than the data makes. `IndicatorUnit.ThousandsCount` prints the
   same suffix without the sign.

## 6.11 Heatmap column groups

Ten bare factor codes in a row do not say which are macro releases and which are
price-derived, so reading the matrix required already knowing the model. Columns
now carry a spanned category header, in EdgeFinder's shape.

`HeatmapGroups.Order` is the single definition of the sequence — Technical,
Positioning, Growth, Inflation, Labour, Policy, Sentiment — reading outside-in:
what price and speculators are doing now, then the releases that explain it,
then policy, which is where the macro story lands rather than where it starts.

Sorting is `(group, DisplayOrder)`, NOT `DisplayOrder` alone. The catalogue's
order interleaves categories — RATE and YIELD are both policy at positions 1 and
8, GDP/PMI/RETAIL have LABOUR between them — and a spanned header over a
non-contiguous run draws a category's name twice, or worse, over columns that
belong to another group. `HeatmapGroupingTests` asserts every category forms one
unbroken run over the real seed, and that an unlisted category sorts into a
trailing group rather than throwing.

`lib/heatmap/groups.ts` mirrors the order for the OFFLINE path only; the API is
the authority and the real path receives factors already sorted. Group labels
come from a separate short set (`categoryShort`), because the full names are the
widest text in their column — "Хөдөлмөрийн зах зээл" over one 84px column
stretched it to 139px, and a heatmap whose columns are different widths stops
reading as a matrix. The full name is the `title`.

**What the grouping exposed:** at the time it shipped, the live profiles scored
seven factors and the Growth group was EMPTY — GDP, PMI and RETAIL had been
retired in profile v2 and never returned. A flat row of codes hid that
completely; a labelled group with nothing under it did not. Profile v7 (§6.10b)
filled it with GDP the same day, and Labour now spans two columns.

## 6.12 Chart date labels do not go through Intl

Building the COT table surfaced a bug that had been live in every client-side
chart: `Intl.DateTimeFormat('mn-MN', { month: 'short' })` returns
`2026 оны 8-р сарын 4` under Node's full ICU and `Aug 4, 2026` in a Chrome
without the Mongolian locale. In a `'use client'` component that is a hydration
mismatch on every label, and in the browser it is simply the wrong language.

The same call carried a second defect: `new Date("2026-08-04")` is UTC midnight,
and Intl renders it in the viewer's zone, so west of Greenwich a date-only value
labelled itself 3 August.

`formatAxisDate(iso, locale, 'day' | 'month' | 'full')` in `lib/format.ts` splits
the ISO string directly and assembles the label from numeric parts — no locale
data, no `Date` construction, identical on both sides of hydration. Mongolian
stays numeric (`2026.08.04`), matching the convention `formatDateInZone` already
set, because Mongolian month names are inflected and hand-rolling them would
duplicate locale data we cannot verify. Textual months exist only for English,
where the data is always present. Both the COT and trend detail charts use it.

## 7. API contracts

Base: `/api/v1`. All responses already localized. All timestamps UTC ISO-8601.

| Method | Route | Purpose |
|---|---|---|
| GET | `/top-setups?market=&sort=&limit=` | Dashboard ranked list (from `mv_latest_asset_scores`) |
| GET | `/heatmap?market=` | Matrix (from `mv_heatmap_latest`) |
| GET | `/assets/{symbol}` | Detail: overall score, bias, factor rows |
| GET | `/assets/{symbol}/history?from=&to=` | Score history |
| GET | `/factors` | Factor catalogue + localized descriptions (education layer) |
| GET | `/indicators` | Indicator catalogue |
| POST | `/auth/*` | Identity: register, login, refresh, password reset |
| POST | `/admin/releases` | Ingest indicator release (idempotent on natural key) |
| POST | `/admin/series/{code}/observations` | Ingest series observations |
| POST | `/admin/scores/calculate` | Trigger a scoring run |
| GET | `/meta/profiles/{market}/active` | Active profile + weights — transparency |
| POST | `/admin/releases/sync?indicatorCode=&currency=` | Ingest releases from the mapped provider |
| GET | `/admin/sync/status` | Per-source schedule, cadence, last change, overdue flag |
| POST | `/admin/sync/run?force=` | Run one scheduler tick manually (same path as the worker) |
| POST | `/admin/cot/sync?indicatorCode=&code=` | Refresh the raw COT legs (also runs inside every indicator tick) |

Representative shapes:

```
TopSetupItem      { symbol, name, market, score, bias, coverage, dataAsOf }
AssetDetail       { symbol, name, market, score, bias, baseline: 50,
                    coverage, isSufficient, engineVersion, profileVersion,
                    dataAsOf, calculatedAt, factors: FactorContribution[] }
FactorContribution{ factorCode, factorName, category, rawValue,
                    normalizedScore, weight, contribution, explanation }
HeatmapResponse   { factors: FactorSummary[], rows: HeatmapRow[] }
FactorSummary     { code, name, shortName, displayOrder, category }
HeatmapRow        { symbol, name, market, cells: { factorCode, normalizedScore }[] }
```

`GET /meta/profiles/{market}/active` exists because "transparent scoring" is the product promise. Users should be able to see the exact weights that produced their number.

### Authorization

Everything under `/api/v1/admin` requires the `admin` policy. The requirement is
attached by a route convention in `MapFeatureEndpoints`, not by a
`RequireAuthorization` call per endpoint — the per-endpoint version fails by
looking identical to the protected version, and `AdminAuthorizationTests` reads
the built endpoint table to prove no admin route slipped through.

Every macro route stays anonymous, which the same test asserts in the other
direction. Per-trader data and the reasoning behind all of this live in
[journal-module.md](journal-module.md) §3.

### Ranking: score vs conviction

`/top-setups?sort=` takes `score` (default) or `conviction`.

`score` is the league table — highest first — and is what Markets shows.

`conviction` orders by `|score − 50|`. The distinction matters as soon as a `limit` is applied, because **a low score is not a weak setup, it is a strong bearish one**. Score-ordered truncation stacks the entire short side at the bottom and then cuts it off. On the 2026-08-08 board, `limit=8` over 10 assets kept USDJPY at 49.0 — one point off neutral, the least informative reading in the universe — and dropped NASDAQ at 36.8, which was the second-furthest from neutral. Ties break bullish-first then by symbol, so the same board always ranks the same way.

The dashboard requests `sort=conviction` and the full ranking, then trims for display **after** its market tabs have filtered. Trimming first was a real defect: the only metal fell outside the cut, so the Metals tab rendered an empty state while the asset was scored, sufficient and 100% covered.

Two consequences worth stating:

- The neutral divider line is only drawn under `sort=score`. Under conviction the rows cross 50 repeatedly, so a single line would land somewhere arbitrary.
- Enum query parameters are parsed case-insensitively (`Shared/QueryEnum`). Minimal APIs bind enums with the case-sensitive `Enum.TryParse` while responses serialize them camelCase, so before this the API rejected the values it emitted: `?market=forex` was a 400 and only `?market=Forex` worked. Unknown values still 400, now with the allowed list in the body.

---

## 8. Folder structure

```
D:\ScorecardProject\
├─ backend\
│  ├─ src\Scorecard.Api\
│  │  ├─ Features\
│  │  │  ├─ TopSetups\GetTopSetups\        Endpoint, Request, Response, Handler
│  │  │  ├─ Heatmap\GetHeatmap\
│  │  │  ├─ Assets\GetAsset\ , GetAssetHistory\
│  │  │  ├─ Factors\ListFactors\
│  │  │  ├─ Indicators\ListIndicators\
│  │  │  ├─ Ingestion\IngestRelease\ , IngestObservations\
│  │  │  ├─ Profiles\GetActiveProfile\
│  │  │  └─ Scores\CalculateScores\
│  │  ├─ Scoring\                          ← domain module, NOT a slice
│  │  │  ├─ Abstractions\   IScoringStrategy, IScoreContributor,
│  │  │  │                  ScoringContext, FactorContribution
│  │  │  ├─ Contributors\   InterestRate, Inflation, GDP, PMI, Employment,
│  │  │  │                  RetailSales, DollarStrength, Yield, Sentiment
│  │  │  ├─ Normalization\  Surprise, Trend, Percentile
│  │  │  ├─ Strategies\     MacroScoringStrategy
│  │  │  ├─ ScoringDataLoader.cs
│  │  │  ├─ ScoringEngine.cs
│  │  │  └─ EngineVersion.cs
│  │  ├─ Infrastructure\
│  │  │  ├─ Database\
│  │  │  │  ├─ AppDbContext.cs, Configurations\
│  │  │  │  ├─ ReadModel\   LatestAssetScoresQuery, HeatmapQuery,
│  │  │  │  │               AssetDetailQuery      ← MV swap point (§6)
│  │  │  │  └─ Seed\        reference data + fixtures\*.json
│  │  │  ├─ Localization\ LocalizedText, LocaleContext, middleware
│  │  │  └─ Time\       IClock
│  │  ├─ Shared\        Result, IEndpoint, ValidationFilter, Paging
│  │  ├─ Migrations\
│  │  └─ Program.cs
│  └─ tests\Scorecard.Api.Tests\
│     ├─ Scoring\                          ← where the real test effort goes
│     └─ Features\
├─ frontend\                               ← TypeScript
│  ├─ app\[locale]\
│  │  ├─ layout.tsx
│  │  ├─ page.tsx                          dashboard: top setups + heatmap + filters
│  │  └─ assets\[symbol]\page.tsx
│  ├─ components\ui\ , top-setups\ , heatmap\ , asset-detail\
│  ├─ lib\ api-client.ts, query-client.ts, format.ts, tz.ts
│  ├─ types\ api.ts                        ← generated from OpenAPI
│  ├─ messages\ mn.json, en.json
│  ├─ i18n\ routing.ts, request.ts
│  └─ middleware.ts
├─ docker\ Dockerfile.api, Dockerfile.web, docker-compose.yml
└─ docs\
   ├─ architecture.md                      ← this file
   ├─ adr\
   ├─ glossary-mn.md                       ← terminology contract (you author)
   └─ scoring-spec.md                      ← the actual weights, in prose, before code
```

### Structural decisions

- **`Scoring/` is a sibling of `Features/`, not inside it.** Vertical slicing says don't share prematurely; the engine is the one thing legitimately shared (written by `CalculateScores`, read by `GetAsset` and `GetHeatmap`) and it has domain rules independent of HTTP. Forcing it into a slice would create slice-to-slice imports, which is worse than a named domain module.
> **Superseded 2026-12-12** by [platform-development-plan.md](platform-development-plan.md) §2.2 and step R0: the API moves to Controller → Service, with repositories only for write-side aggregates (no generic repository) and read projections staying on `DbContext` inside services. The platform's other modules and the team's other projects use this layered shape. The three bullets below (no repository, Endpoint → Handler, auto-registered endpoints) are kept because they explain how the Macro code was written, not because they still describe it.

- **No repository pattern.** `DbContext` is injected into handlers directly — it is already a unit of work plus repository.
- **No MediatR.** Endpoint → Handler → DbContext. Three hops, fully traceable. MediatR earns its cost through pipeline behaviors at scale, not at nine endpoints.
- **Endpoints auto-register** via an `IEndpoint` marker and assembly scan, so adding a slice never touches `Program.cs`.
- **Frontend types are generated from the OpenAPI document**, not hand-written. Hand-maintained types for nested models drift from the API within weeks; generation makes the contract enforced rather than aspirational.
- **`docs/scoring-spec.md` is written before `Scoring/*.cs`.** Weights are a product decision. Writing them in prose first prevents the classic failure where scoring logic quietly becomes whatever the code happens to do.

---

## 9. Decision log

**Approved and incorporated:** `FactorCode` namespace · single `MacroScoringStrategy` composed from contributors · `Coverage` / `IsSufficient` · immutable versioned profiles · baseline score 50 · no materialized views in MVP (read model designed for later swap, §6) · manually seeded data with admin ingestion · fixed 10-asset universe.

**Discovered while specifying the scoring model** (detail in `scoring-spec.md`, consolidated in its §11):

| Addition | Why it is not optional |
|---|---|
| `factors.scope` | Without it, `DXY` and `YIELD` are halved on every pair by the differential rule |
| `profile_weights.polarity` | Without it, equity indices score growth data backwards |
| `indicators.band_minor` / `band_major` | Surprise thresholds must be data, or every new indicator is a deploy |
| `indicators.max_age_days`, `market_series.max_age_days` | Stale data is worse than missing data — it looks authoritative |
| `Market.DollarIndex` | Prevents the DXY asset being scored by the DXY factor |

**Discovered while automating ingestion (C2):**

| Addition | Why it is not optional |
|---|---|
| `sync_schedules.cadence` | Publication rhythm differs per source; a nightly job is either wasteful or late |
| `sync_schedules.last_change_at` | Distinct from `last_success_at` — a monthly feed succeeds sixty times between prints, so only the gap since a *change* detects silence |
| Claim-before-poll | A process that dies mid-tick must cost one interval, not retry forever on restart |
| Capped backoff | Uncapped exponential leaves a recovered source stranded long after the provider is healthy |

**Discovered while integrating international sources (C3b):**

| Addition | Why it is not optional |
|---|---|
| `indicator_sources` | CPI comes from three providers depending on the currency; a column on `Indicator` cannot say that |
| Advisory lock on the tick | Claiming does not stop a tick already in flight; two overlapping runs violated the release unique index |
| `RealShare` instead of a boolean | After C3b every FX pair is partly real, and one flag cannot distinguish 60% from 5% |
| `CPI_YOY.max_age_days` 60 → 130 | One indicator now serves seven currencies and New Zealand publishes quarterly |

**Still open:**

1. **`glossary-mn.md` ownership** — the Mongolian explanation templates in `scoring-spec.md` §9 are drafts pending native review. This blocks UI copy, not backend work.
2. **Seed fixture authorship** — who supplies the ~8 currencies × 6 indicators of realistic release data, plus DXY / US10Y_REAL history (≥60 observations for the percentile window to activate).

## 6.13 Admin surface — the scheduler's window

Settings gains an operator section, visible only to holders of the `admin` role.

`GET /api/v1/me` exists because Identity's bearer tokens are opaque: a client
cannot read a role out of one, so without this the UI would have to probe an
admin endpoint and infer the answer from a 403. It returns the roles plus a
derived `isAdmin` — a client that string-matches a role name is a client that
will eventually match the wrong one.

**Hiding the panel is a courtesy, never a control.** Every admin endpoint keeps
its own `AuthorizeAttribute` from the route convention; `/me` only decides
whether to OFFER an action.

Reads go through `apiGetPrivate` (bearer, `cache: 'no-store'`) and the page is
`force-dynamic`. Next's fetch cache is keyed by URL and shared across every
visitor, so a cached schedule table would hand one operator's view to the next
request — and, worse, would show a stale scheduler as a healthy one.

The manual run is a Server Action calling `apiPostPrivate`, not a client fetch:
the bearer token stays in the httpOnly cookie, and Next verifies the request
origin on an action so the button cannot be pressed from another site. It hits
`POST /admin/sync/run?force=true` — the SAME code path the background worker
runs, under the same cluster-wide advisory lock, so pressing it during a
scheduled tick is refused rather than overlapping.

What the panel reports comes back from the tick itself rather than being
guessed: sources polled, sources changed, sources failed, assets rescored. An
empty tick says so explicitly — "nothing was due" — because a button that did
exactly what it should otherwise reads as a button that did nothing.

The table separates **last success** from **last change**, which is the whole
reason the schedule stores both: a monthly source answers successfully sixty
times between prints, so only the gap since the last CHANGE distinguishes a
quiet feed from a broken one. Overdue and failing are likewise separate counts —
overdue means silent past its cadence, failing means the poll threw.

## 6.14 Silver — a new asset with no profile change

XAGUSD joins Metals and inherits `Metals Core v7` whole. That is the claim the
market-level profile exists to make: silver's macro drivers ARE gold's — real
yields, the dollar, policy rates, inflation — so a second precious metal needs
seed rows, not a scoring decision.

Sources, all probed live 2026-08-22:

| Feed | Source | Depth |
|---|---|---|
| COT | `SILVER - COMMODITY EXCHANGE INC.` | 451 weekly reports to 2018-01-02 |
| TREND | Alpha Vantage `SLV` | daily, current |
| Seasonality | `monthly:SLV` | 244 months to 2006 |

`SLV` is accepted for the same reason `GLD` was: a PHYSICALLY BACKED trust, so
its price is the metal plus a slow fee drag rather than a futures roll. Only the
3d/14d crossover is read, and a constant drag cannot move a crossover.

Oil was considered in the same pass and declined. Its price is structurally two
to four business days stale — FRED's `DCOILWTICO` and Alpha Vantage's `WTI`
endpoint return IDENTICAL numbers because both source from the EIA, so no free
provider is current. A "3-day average" would really be days t−3 to t−5, which is
the DXY lesson at smaller scale. Its COT is worse: the NYMEX benchmark
(`WTI-PHYSICAL`) lost its history to the February 2022 rename and reads net long
+122K, while the ICE Europe contract keeps full depth and reads net SHORT −17.5K.
Contract choice would flip the factor's sign. And the Metals profile puts 46% on
DXY plus YIELD, which explain gold and do not explain crude.

### Two defects silver exposed

**Assets were the one reference table with no reconcile path.** Sources and
schedules for XAGUSD appeared on restart; the asset row did not, because
`SeedReferenceAsync` skips a populated database and nothing else inserted it.
The symptom was a market that ingested data nobody scored.
`ReconcileAssetsAsync` closes it, replacing exposures wholesale rather than
diffing (the set is two rows and its shape IS the asset's definition) and
deactivating rather than deleting anything dropped from the seed, because
historical scores still point at it under rule R2.

**Three price-decimal rules that disagreed.** The trend board used
`>=1000 ? 0 : >=100 ? 2 : 4`, the detail chart's axis used `>=100 ? 0 : 4`, and
the API's TREND label used `>=100 ? 0 : 4` while its comment claimed it matched
the frontend. None had a band for an instrument priced in tens, so silver
printed as `62.7200` and its axis as `49.0000`. `priceDecimals` in
`lib/format.ts` is now the single rule — `>=1000` none, `>=10` two, otherwise
four — mirrored once in `TrendContributor`. It also fixes a defect nobody had
noticed: USDJPY had been printing `152` with the pip rounded away.

## 6.15 S&P 500 — the rename trap, third occurrence

SPX joins Indices and inherits `Index Core v7` unchanged, the same way silver
joined Metals. Three feeds, each chosen against a live probe on 2026-08-23.

**COT is where the care went.** The CFTC has now retired three of the names this
project would once have guessed:

| Name | Status |
|---|---|
| `E-MINI S&P 500 STOCK INDEX - CME` | **frozen 2022-02-01**, still answering, 370 rows |
| `S&P 500 STOCK INDEX - CME` | dead 2021-09-14 |
| `E-MINI S&P 500 - CME` | live, 237 weeks from the 2022 rename |
| `S&P 500 Consolidated - CME` | **live, 607 weeks to 2015** ← seeded |

The consolidated series wins because it spans the rename. Preferring it is only
safe because the two live candidates AGREE on the current reading — net −15.7K
against −10.6K, long share 48.6% against 49.1%. That agreement is the test;
crude oil failed it, where the NYMEX and ICE contracts disagreed on the sign.

**TREND uses FRED's `SP500`, which keeps a rolling TEN YEARS.** S&P restricts
redistribution, so the series is truncated rather than discontinued. Ample for a
14-day average.

**Seasonality deliberately does NOT use it.** A screen whose entire finding is
that ten-year windows manufacture patterns cannot be sourced from a ten-year
window. `monthly:SPY` reaches 1999 — 321 months against SP500's 120. The result
justifies the choice: SPX shows 1 reliable month in 12 over the full history.

### Notes from the rollout

- **The Alpha Vantage burst limit is one request per second**, and a tick that
  polls two AV sources back to back trips it. Both times it happened — silver
  and SPX — the scheduler recorded the failure, backed off five minutes and
  succeeded on retry with no intervention. The design worked; it is recorded
  here so the first-attempt failure in the logs is not mistaken for a fault.
- **Gold and silver currently score identically (51.1).** Coincidence, not
  wiring: their raw inputs differ by an order of magnitude (COT 217.9K against
  23.6K, closes 423.36 against 62.72) and merely normalise to the same bands
  this week. `SilverTests` pins them apart on the fixture, where they are staged
  to diverge.
- **NASDAQ took the same upgrade** the following day, on request. It read
  `NASDAQ MINI` (237 weeks from the 2022 rename) and now reads
  `NASDAQ-100 Consolidated`, which carries 607. Two reasons: depth, and
  comparability — the two index assets sit side by side on the board, so a
  percentile over 4.5 years next to one over 11.6 would not mean the same thing.
  The re-sync deepened the stored history from 237 rows to 434 (capped by our
  own eight-year fetch window, not the source).

  The consolidated series is a BROADER measure — e-mini plus micro on a common
  notional. Probed 2026-08-23: the two agree on the last two weeks (-10.4K vs
  -12.1K, long share 47.07% vs 46.46%) and diverge on the third (-14.6K vs
  -35.0K), same sign throughout. The gap is the micro contract, which is
  positioning the mini alone never counted.

  **The score did not move** — 29.7 before and after, COT still -2. The bands are
  discrete, and both windows put the current reading in the bottom one. Worth
  recording: a source change that improves the input is not obliged to change
  the output, and treating an unchanged score as evidence the change failed
  would be the wrong read.

## 6.16 A publication instant is a property of the source, not the cadence

Switching NASDAQ to the consolidated contract surfaced a defect that had nothing
to do with contracts: **for three days a week the COT board and the COT score
disagreed.**

Providers stamp a PERIOD, not a publication instant, so `ReleasedAt` has to be
derived. The rule was one line — `SdmxCsv.PeriodEnd(period, cadence)`, which for
a weekly source is period + 6 days. The CFTC's report is as of Tuesday and
published the following **Friday**, so it was stamped the following **Monday**.
The scoring loader ignores any release stamped ahead of `asOf`, so from Friday
to Monday the engine could not see the newest report — while the COT board,
which reads the newest row outright, showed it immediately.

Measured on 2026-08-23:

| | Board | Engine |
|---|---|---|
| NASDAQ | −12.07K, pct 4 | **−42.91K**, pct 0 |
| XAUUSD | 222.19K, n=2 | **217.94K**, n=1 |

This is the same failure §6.8 records having fixed once. That fix aligned the
percentile WINDOW; it did not align **which row is latest**, and the second half
went unnoticed because it is only visible three days out of seven.

`IndicatorSource.PublicationLagDays` (nullable) now carries the schedule, and
`SyncReleasesHandler.PublishedAt` prefers it over the cadence default. It has to
live on the SOURCE because the two weekly feeds in this model publish
differently: the CFTC report is Tuesday + 3, while FRED's jobless claims cover
the week ending Saturday and land the following Thursday, + 5. One "weekly" rule
cannot be right for both.

The default stays period-end and stays deliberately conservative. A stamp that
is too LATE merely delays a factor; a stamp that is too EARLY would score a
number before anyone could have traded on it, which is the one error this model
must not make. `PublicationStampTests` pins that direction explicitly, along
with the CFTC and claims schedules and a guard that every CFTC source declares
the lag — one that missed it would reopen the disagreement for a single market,
which is far harder to spot than all of them being wrong together.

Existing rows re-stamp themselves: the sync already compares `ReleasedAt` and
corrects it, so one poll per source fixed the whole history. Board and engine now
agree on all four asset-level markets, and the scores moved accordingly — NASDAQ
29.7 → 33.7, gold 51.1 → 53.3, silver 51.1 → 46.5, because the engine is finally
reading the week the screen was already showing.

## 6.17 Backtest — do the weights point the right way?

`POST /api/v1/admin/backtest?from=&to=&factors=` replays the live engine month by
month. Not a trading backtest — no positions, costs or sizing. It asks one
question: when the score leaned one way, did the next month go that way?

It reuses the engine rather than reimplementing it: `ScoringDataLoader.Project`
called with a past `asOf`, the same contributors, the same strategy. The loader
already filters on `ReleasedAt <= asOf`, so each month scores only on what had
been published by then — look-ahead is excluded by construction, not by a second
implementation that would have to be kept honest. Fixture rows (`Source =
Manual`) are excluded, so a factor cannot look covered across years it was never
observed in. Weight experiments (`BacktestMath.WithWeightScaled`) build
DETACHED profile copies; the stored profile is never touched (rule R3).

Definitions, pinned by `BacktestMathTests`: a hit is the score's side of 50
matching the sign of the next month's close-to-close return; scores within ±2.5
of neutral are excluded (no directional claim was made); a flat month counts
against; fewer than 30 usable observations withholds the rate; IC is Spearman
on ranks so one fat-tailed month cannot dominate.

The admin endpoint is the product surface. `LiveBacktestHarness` (xUnit,
skipped unless `BACKTEST_OUT` is set) is the operator path that wrote the
results below — it boots the real host in Development and calls the handler
directly, which is how the run happened without anyone typing the admin password
into a tool.

### Run of 2026-08-24, profile v7

Two layers, because the factors do not share a history: the four macro
factors plus DXY/YIELD reach 1999 (FRED's `DFII10`/`DTWEXBGS` were deepened to
2003/2006 for this — `SyncSeriesHandler` gained a `from` override; the live
252-day window is unaffected, confirmed at the 90th percentile before and after),
while COT/TREND/CLAIMS begin in 2018.

**Layer 1 — macro + dollar, 1999–2026, 331 months.**

| Market | n | hit | IC |
|---|---:|---:|---:|
| Forex | 999 | **57.1%** | +0.135 |
| Metals | 454 | 53.5% | +0.042 |
| DollarIndex | 226 | 54.0% | +0.082 |
| Indices | 530 | 54.1% | +0.103 |

**Layer 2 — all nine factors, 2018-06 → 2026-07, 98 months.**

| Market | n | hit | IC |
|---|---:|---:|---:|
| Forex | 564 | **60.5%** | +0.196 |
| Metals | 183 | 53.0% | +0.100 |
| DollarIndex | 90 | 52.2% | +0.158 |
| Indices | 175 | 54.3% | −0.027 |

The standard error of a hit rate is ≈ √(p(1−p)/n): about **1.6pp at n≈1000,
3.7pp at n≈180, 5.3pp at n≈90.** That is the ruler every delta below is read
against.

### What the experiments say

- **Forex is the model working.** 57.1% over 27 years on 999 calls is ≈4.5
  standard errors above coin-flip; 60.5% with the full model is further still.
  Removing any single factor costs 0.6–3.2pp; the largest cost is DXY (−3.2pp
  on layer 1), then RATE (−1.7), CPI (−1.5). No ±30% move on any factor clears
  noise in either direction. **The Forex weights are defensible as they stand.**
- **Metals is near coin-flip (53%), and gold alone is AT coin-flip** (50.4% on
  228 calls, IC −0.001). Silver carries the market (56.6%). The only
  clearly-costly removal is YIELD (−3.5pp) — it is doing real work — while no
  addition helps. The profile's thesis (gold = dollar + real yields) is not
  refuted, but it does not forecast gold's monthly direction either.
- **DollarIndex: CPI is the load-bearing factor.** Removing it costs 4.0pp on
  layer 1 and 5.2pp on layer 2; scaling it ×1.3 on layer 2 ADDS 4.8pp (n=90, so
  ≈1σ). The other direction is the interesting one: removing YIELD, GDP or
  LABOUR each *improves* the rate by 1.4–2.9pp across BOTH layers. On n=90 none
  is significant alone, but three factors moving the same way on two windows is
  a pattern worth a second look.
- **Indices is the weakest.** 54% hit, IC −0.027 on the full model; SPX exactly
  50.0%. TREND is the one factor that clearly earns its place (−5.3pp if
  removed). RATE ×1.3 costs 5.2pp on layer 1 — the polarity −1 on rates is
  correct but already at its useful weight. Removing CPI or YIELD *improves*
  layer 2 by ~2.9pp each, which at n=175 is ≈0.8σ — suggestive, not conclusive.

### What this does not say

It does not say the weights are optimal; it says they are not wrong in a
detectable way on Forex, and that on the three single-asset markets the sample
is too small to separate most ±30% moves from noise. Anyone tempted to tune
weights to these numbers should note that a 9×3 experiment grid on n=90 will
produce a "+4.8pp" somewhere by chance alone. The defensible reading is: keep
Forex as is; treat DollarIndex's CPI and Indices' TREND as confirmed anchors;
and treat the "removal helps" findings on DollarIndex and Indices as hypotheses
to re-test when the full-model window is twice as long.

## 6.18 Gold's monthly direction is not predictable from free macro signals

Asked directly — "what do we add to predict gold's next month?" — the answer was
measured rather than designed. Ten classic candidates were evaluated on 21 years
of monthly closes (2004-12 → 2026-07, ~260 observations): gold's own 1/3/12-month
momentum, 1- and 3-month real-yield changes (inverted), the engine's own
real-yield-level percentile, dollar-index changes, breakeven-inflation changes,
and VIX level and change. Script: scratchpad `gold/candidates.js`.

The trap in this test is the base rate: gold rose in **53.5% of months and 61.2%
of 3-month windows** over the sample, so "always long" is the bar — not 50%.

**No candidate cleared it.** Best at one month was 12-month momentum at +1.0pp
over the base (SE ±3.2pp — noise); every other signal, including every
real-yield variant, scored at or below the constant bet. At three months every
single candidate UNDERPERFORMED always-long. The engine's own gold reading
(50.4% hit in the §6.17 backtest) is not a defect of the weights; it is what
honest inputs produce on an asset whose monthly direction free data does not
forecast. If a public monthly gold signal existed, it would be arbitraged away —
this measurement is the expected result, now pinned to our own data.

Consequence for the product: gold's score is a MACRO BACKDROP reading
(supportive or hostile environment), and must be presented as that — never as
next-month direction. The founding no-prediction rule turns out not to be only
an ethical stance; for gold it is the empirically correct one. What retains
value for XAUUSD traders in this model: COT crowding extremes, the trend state
(where price is), the real-yield regime as context, and the seasonality screen's
debunking of calendar patterns — inputs to risk and sizing, not direction calls.

## 6.19 Calibration — does distance from neutral mean anything?

The question that decides whether the score is information or decoration: is a
score far from 50 RIGHT more often than one near 50? `points=true` on the
backtest endpoint (and `Dump_points_for_calibration` in the harness) emits every
baseline (score, forward-return) point; bucketing by |score − 50| answers it.

First, the premise check: the score does NOT sit near neutral most of the time.
Across the full-model window, 29% of asset-months fall in 45–55 (Forex 36%,
Metals 16%). The product spends most of its life making a directional claim.

**Forex, full model 2018–2026, is cleanly calibrated:**

| Score band | n | hit |
|---|---:|---:|
| 50 ± 2.5 | 113 | 54.0% |
| 52.5–55 / 45–47.5 | 129 | 58.9% |
| 55–60 / 40–45 | 194 | 58.2% |
| 60–65 / 35–40 | 139 | 60.4% |
| **65+ / 35−** | 102 | **66.7% ±4.7** |

Monotone: the further from neutral, the more often right. Two-thirds at the
extremes is what a usable indicator looks like, and it licenses reading the
Forex score as CONVICTION — including the neutral reading, which at ~54% is an
honest "macro gives no edge this month, do not force it".

The rest is equally instructive in the other direction. Metals shows no
calibration (extremes hit 50.0% on the full model) — a strong gold score is not
a stronger claim, consistent with §6.18. DollarIndex and Indices are too small
and too jagged to certify (n per bucket 8–99, no monotone pattern). And the
macro-only 27-year layer is NOT calibrated (extremes 55.3%, neutral 60.0%) —
calibration appeared with the v5–v7 additions (TREND, COT, CLAIMS), which also
lifted the aggregate hit rate from 57.1% to 60.5%. The layer-1 neutral bucket's
60% is a base-rate artefact: slightly-above-50 scores on secularly rising assets
collect free hits.

Product consequence: conviction can be SHOWN, per market, as measured history —
"scores at this distance from neutral have been right X% of the time (n=…)" on
the asset page, forex only. Metals must never carry such a label. Not
implemented yet; recorded here as licensed by the data.

## 6.20 Five display tiers

A user caught SPX at 37.7 labelled "neutral". Mechanically correct — the stored
bias flips only at the profile's 65/35 thresholds — but §6.19 had just measured
the 35–45 band carrying a real lean (~58–60% on forex). Three labels were hiding
a distinction the data supports.

Display now derives five tiers from the score alone, boundaries on the
calibration bands (a boundary score belongs to the directional side):

| Score | mn | en |
|---|---|---|
| ≥ 65 | Өсөлттэй | Bullish |
| 55–65 | Өсөх хандлагатай | Leaning bullish |
| 45–55 | Чиглэлгүй | Directionless |
| 35–45 | Буурах хандлагатай | Leaning bearish |
| ≤ 35 | Бууралттай | Bearish |

`tierFromScore` in `lib/score.ts` is the single definition; the badge, the
asset-page gauge (now five arc zones with ticks at 35/45/55/65), the heatmap
score column and the score badge all read it. The STORED bias is untouched —
three-valued, thresholds in the profile, history not rewritten — so the API
contract and every persisted row stay as they were; tiers are presentation.
The markets-page bias filter still filters on the stored three-value bias.

## 6.21 Dashboard UI audit (2026-08-24)

Measured, not eyeballed: geometry and colour read out of the live DOM at
1280/768/375 in both themes, ratios computed from the theme hexes.

Clean at desktop: no horizontal overflow, no clipped text, both header rows of
the grouped heatmap intact. Three real defects found and fixed:

1. **The lean tier tones failed WCAG.** `text-neg/70` on the dark surface
   measured **3.03:1** (AA needs 4.5 for this size); `text-neg/80` in the badge
   3.57:1. Alpha fades a colour toward its background by construction, so
   opacity was the wrong mechanism for "weaker claim". Lean text is now
   full-strength — dark 7.44/5.45:1, light ≥4.91:1 — and the lean/strong
   distinction rides on badge tint (5% vs 10%), ring (15% vs 25%), icon shape
   and the label itself. A measurement note: opacity-modified Tailwind colours
   resolve to `oklab(... / a)`, which a naive rgb() parser reads as garbage —
   ratios for such tokens must be computed from the theme hex.
2. **20px tap targets.** The heatmap-preview row-symbol buttons measured 47×20
   on a phone (compact mode hides the asset name that gave them height).
   `py-1.5` lifts them to ≥32px. Section links ("view all") got `min-h-8` for
   the same reason.
3. **The score bar pushed the mobile table wider for nothing.** Hidden below
   `sm`; the number and tier badge carry the same reading, and the table stays
   inside its own scroll container either way.

One measurement trap for future audits: a BACKGROUND browser tab reports
`clientWidth 0` and every overflow check "fails". Front the tab before
measuring — the first light-theme pass reported a phantom overflow this way.
