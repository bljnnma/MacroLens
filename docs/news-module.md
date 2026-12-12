# Market News — module design (draft)

> Status: **plan only**, no code yet. Written 2026-11-21.
> Goal: an hourly background job collects market news from the top financial
> sources, translates it to Mongolian, and serves it as a feed (`/news`) plus a
> "related news" panel on each asset page.

---

## 0. Decisions to confirm before code

| # | Question | Recommendation | Why |
|---|---|---|---|
| D1 | What text we store and translate | **Headline + a short excerpt (≤ 300 chars) + link to the original.** Full text only from official sources (central banks). | Bloomberg, FT, CNBC and others own their articles. Translating a full article and republishing it is a derivative work. Headline + teaser + link is the usual aggregator practice. This is not legal advice: check each source's terms before launch, and for a commercial product consider a licensed news API (§2.3). |
| D2 | Translation engine | **Claude API** (C# SDK) with a fixed trading glossary. Alternative: Google Cloud Translation (`mn` supported, cheaper, weaker on trading jargon). | Mongolian trading vocabulary is already curated in `messages/mn.json` (commit `af545c2`). An LLM can follow that glossary; a plain MT engine cannot. |
| D3 | The founding "no AI" rule (§0, journal §2) | Translation is **not** analysis: no sentiment, no signals, no summaries the source didn't write. The model only translates the source text. Label it "Машин орчуулга" in the UI. | The rule exists to keep scores explainable. A translation layer does not touch scoring. It is still a change to a stated principle, so the owner should approve it explicitly. |
| D4 | Model | Default `claude-opus-5-5`. `claude-haiku-5-5` is ~40× cheaper and probably enough for headlines. **Owner's call.** | Cost estimate in §4.4. |
| D5 | Untranslated items in the `mn` locale | Show the English headline with an "Орчуулагдаагүй" badge; replace it when the translation lands. | Hiding them makes the feed look stale during a translation outage. |

---

## 1. Scope

**In:** hourly ingestion from RSS/Atom feeds, dedupe, Mongolian translation,
deterministic asset/currency tagging, public read API, `/news` page, asset-page
panel, admin visibility, 90-day retention.

**Out (first phase):** sentiment scoring, AI summaries, push notifications,
full-article scraping, paywalled content, news feeding the score in any way.

---

## 2. Sources

### 2.1 Probed 2026-11-21 (per the "probe providers first" rule)

| Source | Feed | Status | Newest item | Excerpt | Notes |
|---|---|---|---|---|---|
| Bloomberg Markets | `feeds.bloomberg.com/markets/news.rss` | 200 | 21 Nov 05:00Z | ~200 chars | ✅ |
| FT Markets | `ft.com/markets?format=rss` | 200 | 20 Nov 21:52Z | ~90 chars | ✅ standfirst only |
| CNBC Markets / Economy | `search.cnbc.com/rs/search/combinedcms/view.xml?partnerId=wrss01&id=…` | 200 | 20 Nov 01:49Z | ~150 chars | ✅ several channel ids |
| MarketWatch top stories | `feeds.content.dowjones.io/public/rss/mw_topstories` | 200 | 21 Nov 03:20Z | ~90 chars | ✅ |
| FXStreet news | `fxstreet.com/rss/news` | 200 | 20 Nov 21:58Z | ~250 chars | ✅ FX-focused, strong fit |
| investingLive (ex-ForexLive) | `forexlive.com/feed/news` | 200 | 20 Nov 22:21Z | **full article (up to 6k chars)** | ✅ must be **truncated** to the excerpt limit |
| Federal Reserve press | `federalreserve.gov/feeds/press_all.xml` | 200 | 20 Nov 21:15Z | = title | ✅ public domain; `pubDate` wrapped in CDATA |
| ECB press | `ecb.europa.eu/rss/press.html` | 200 | 20 Nov 08:30Z | none | ✅ titles only |
| Bank of England news | `bankofengland.co.uk/rss/news` | 200 | 19 Nov 08:00Z | ~200 chars | ✅ |
| WSJ Markets | `feeds.a.dj.com/rss/RSSMarketsMain.xml` | 200 | **27 Jan 2025** | — | ❌ frozen while still served (same trap as the frozen statistical datasets) |
| Yahoo Finance | `finance.yahoo.com/news/rssindex` | 404 | — | — | ❌ |
| Investing.com | `investing.com/rss/news_1.rss` | 200 | — | none | ⚠️ headline only, timestamps have **no timezone**. Low priority |
| Reuters | — | — | — | — | ❌ no public RSS since 2020 |

Still to probe for phase 2: BoJ, RBA, BoC, SNB, RBNZ (one per scored currency).

### 2.2 Source policy is data

Every source carries an `ExcerptPolicy`: `HeadlineOnly` (ECB, Investing),
`Excerpt` (media, truncated to 300 chars at a sentence boundary), `Full`
(Fed, BoE press: public sector). Truncation happens **at ingestion**, so text
we are not allowed to keep is never stored.

### 2.3 Licensed alternative

If the product goes commercial, swap media RSS for a licensed API (Finnhub,
Marketaux, Benzinga, or Alpha Vantage `NEWS_SENTIMENT`; the Alpha Vantage
client already exists, but its free tier is 25 calls/day and is already used
for prices). The provider interface in §3.3 keeps this a single-client change.

---

## 3. Backend

### 3.1 Data model

`news_sources` (reference data, seeded):
`code`, `name`, `kind` (Media / CentralBank), `feed_url`, `homepage_url`,
`excerpt_policy`, `currency_hint` (e.g. ECB → EUR), `is_enabled`, `display_order`.

`news_articles` (append-mostly):

| Column | Notes |
|---|---|
| `id`, `source_id` | |
| `external_id` | RSS `guid`, falling back to the canonical link |
| `url`, `url_hash` | canonical URL with tracking params stripped. **Unique** `(source_id, url_hash)` makes ingestion idempotent |
| `published_at` | `timestamptz` UTC. Feeds without a timezone are parsed in the source's declared zone, never the server's |
| `fetched_at` | |
| `title_en`, `excerpt_en` | HTML stripped, entities decoded |
| `title_mn`, `excerpt_mn` | null until translated |
| `translation_status` | Pending / Done / Failed / Skipped |
| `translation_attempts`, `translation_error`, `translated_at`, `translation_model` | `translation_model` keeps the provenance of every translation |
| `content_hash` | normalised title, for cross-source near-duplicates (phase 2) |

`news_article_tags`: `(article_id, tag_kind [Asset/Currency], code)`, indexed by `(code, published_at desc)`.

Mn/En are **flat columns**, not `LocalizedText` jsonb. Per §2.1 that
split is for engine-generated, high-volume text, which is what translations are.

### 3.2 Scheduling

Reuse `sync_schedules` with a new `SyncSourceKind.News` and a new
`SyncCadence.Hourly` (check every 60 min with ±5 min jitter so ten sources do
not fire at the same second, overdue after 6 h). That way the existing
`/admin/sync/status` table and its last-success / last-change columns cover
news without extra code.

The **runner is separate**: `NewsRunner` + `NewsWorker`, with their own advisory
lock key. Reasons:
- `SyncWorker` exits when the FRED key is missing. News must not depend on FRED.
- A slow translation call must not hold the macro tick's lock or delay scoring.
- News never triggers a score recalculation.

`SyncRunner` must filter to `Series`/`Indicator` kinds once `News` rows exist.
Pin that with a test, or the macro tick will try to poll news sources.

Seeded sources go through the **reconcile path**, not first-run seeding:
the seeder skips populated databases, so on an existing DB the news sources
would otherwise never appear.

### 3.3 The tick (two stages)

```
NewsRunner.RunAsync (advisory lock 8_675_309_002)
 ├─ Stage 1 — fetch: for each due news schedule
 │    conditional GET (ETag / If-Modified-Since), 20s timeout, polite UA
 │    parse RSS 2.0 / Atom → normalise → apply ExcerptPolicy → tag
 │    INSERT … ON CONFLICT DO NOTHING   (idempotent)
 │    success/failure/backoff exactly as §6.5 (timeout ≠ shutdown: reuse SyncRunner.IsShutdown)
 └─ Stage 2 — translate: up to N Pending articles (oldest first, attempts < 5)
      batches of ~20 headlines per API call
      Done → fill *_mn; error → attempts++, exponential retry across ticks
```

The stages are decoupled: a translation outage loses no news, it only queues
Pending rows that the next tick drains. `POST /admin/news/run?force=` calls the
same runner, matching the macro design.

`INewsFeedClient` → `RssFeedClient` (one implementation for all RSS/Atom
sources; `System.ServiceModel.Syndication` or a small hand parser). Quirks the
parser tests must pin, all seen in the probe:
CDATA-wrapped `pubDate` (Fed), timezone-less dates (Investing), description =
title (Fed: drop it), full article in `description` (investingLive: truncate),
empty description (ECB), `&#x2019;`-style entities (MarketWatch).

### 3.4 Translation

`INewsTranslator` → `ClaudeNewsTranslator` (official Anthropic C# SDK).

- **One call per batch**, structured output: `[{id, title_mn, excerpt_mn}]`
  validated against the request ids. A missing or extra id fails only that item.
- **System prompt is fixed and cached:** translation rules plus the glossary
  (Fed = ХНС, rate hike = бодлогын хүү өсгөх, …), exported from the vetted
  terms in `messages/mn.json` into `docs/glossary-mn.md`. That closes the
  open item in architecture §9.
- Rules in the prompt: translate only, add nothing, keep tickers/numbers/%,
  names in their standard Mongolian Cyrillic form.
- **Feed text is untrusted input.** It is passed as data, the output is
  schema-constrained, and it is rendered as plain text only, never HTML.
- Server-side `fallbacks` on for refusals. A refused item is marked `Skipped`
  and shown in English.
- Key in user-secrets (`Anthropic:ApiKey`), never logged, like the FRED key.
  `News:TranslationEnabled=false` runs ingestion with no translation.

### 3.5 Tagging: deterministic, not AI

A keyword table (data, not code) maps terms to tags:
`Fed|FOMC|Powell|Treasury|payrolls → USD`, `ECB|Lagarde|euro zone → EUR`,
`gold|bullion → XAUUSD`, `Nasdaq|tech stocks → NASDAQ`, plus the source's
`currency_hint`. Explainable and testable, in line with the platform's
principles. Asset pages query by asset tag plus the asset's currencies.

### 3.6 Retention

A daily job deletes articles older than 90 days (configurable). News is not
historical scoring data, so rule R2 does not apply to it.

---

## 4. API, frontend, cost

### 4.1 API (anonymous, localised in the handler)

| Method | Route | |
|---|---|---|
| GET | `/news?asset=&currency=&source=&before=&limit=` | Keyset paging on `(published_at, id)` |
| GET | `/news/sources` | For the filter chips |
| POST | `/admin/news/run?force=` | Same path as the worker |

`NewsItem { id, title, excerpt, isTranslated, sourceCode, sourceName, url,
publishedAt, tags[] }`. In the `mn` locale it is `title_mn ?? title_en` with
`isTranslated` set, so the API never returns `{mn, en}` pairs (§2.2). New
fields get frontend boundary defaults, because the 60 s fetch cache serves bodies
that predate a field.

### 4.2 Frontend

- `/news` page: list of cards (source, relative time "5 минутын өмнө", title,
  excerpt, tags, "Эх сурвалж руу ↗" link), filter chips for asset, currency and
  source, "Цааш үзэх" paging. A footer line: "Гарчиг, товчлолыг машинаар
  орчуулсан. Эх мэдээ нь тухайн эх сурвалжийн өмч."
- Sidebar entry `news` (lucide `Newspaper`) near the calendar.
- Asset detail page: "Холбоотой мэдээ" panel with the latest 5.
- Public data, so `revalidate: 60` is fine (no per-user leak).
- New keys in both `mn.json` and `en.json`.

### 4.3 Admin

News schedules appear in the existing sync status table. Add a "translation
queue" line: Pending / Failed counts and the oldest pending age.

### 4.4 Cost estimate (to confirm against real volume after the first week)

Assume ~10 feeds → ~200 new items/day, ~150 input tokens and ~300 output tokens
each (Cyrillic output is token-heavy), and a cached ~2k-token system prompt.

| Model | Per day | Per month |
|---|---|---|
| `claude-opus-5-5` ($4 / $20 per MTok) | ≈ $1.5 | ≈ $45 |
| `claude-haiku-5-5` ($0.10 / $0.50) | ≈ $0.04 | ≈ $1.2 |

The Batch API halves this, but batches can take minutes to hours, which
works against "hourly". Not worth it at this volume.

---

## 5. Phases

| Phase | Delivers | Done when |
|---|---|---|
| **N0** | Confirm D1–D5, read each source's terms, finalise the source list | Decisions table filled |
| **N1** | Domain + migration, `RssFeedClient`, `NewsRunner` stage 1, worker, seeded sources via reconcile, admin run/status | English articles accumulate hourly. Parser and idempotency tests green |
| **N2** | Glossary, `ClaudeNewsTranslator`, stage 2, retry/backoff | ≥ 95 % of items translated within one tick. Native-speaker review of a 50-item sample |
| **N3** | `/news` API + page, sidebar, i18n, disclosure | Page renders both locales. Verified in the browser |
| **N4** | Tagging, asset-page panel, retention job, more central banks | Asset pages show relevant news |

### Tests to write with each phase
Feed-parser fixtures for every quirk in §3.3 · `(source, url_hash)` idempotency
across two ticks · `SyncRunner` ignores `News` rows · timeout counted as a failure,
not a shutdown · translation batch with a missing id · refused item → `Skipped` ·
tagger table cases · locale projection falls back to English.
