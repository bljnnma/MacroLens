using Scorecard.Api.Domain;
using Scorecard.Api.Scoring.Contributors;

namespace Scorecard.Api.Infrastructure.Database.Seed;

public static partial class SeedData
{
    /// <summary>
    /// The version every market's active profile should be on. Bumping this and
    /// editing <see cref="Profiles"/> ships a new profile through reconciliation;
    /// the previous version is deactivated, never edited (rule R3).
    /// </summary>
    public const int ProfileVersion = 7;

    /// <summary>
    /// Profile v4 — COT on every market.
    ///
    /// v3 (2026-08-09) brought COT back for Forex and DollarIndex once the CFTC
    /// integration gave it a source. v4 (2026-08-10) extends it to Metals and
    /// Indices through ASSET-LEVEL contracts — COMEX gold and the CME Nasdaq
    /// mini — because for those markets the instrument the specs bet on is the
    /// asset itself, not a currency leg. GDP, PMI and RETAIL stay retired —
    /// their reasons still stand:
    /// <list type="bullet">
    /// <item><b>GDP</b> — quarterly, so it can never reach the 12 readings the
    /// level component needs inside the load window; direction-only, capped at
    /// ±1, and three months stale by construction.</item>
    /// <item><b>PMI</b> — ISM and S&amp;P Global are licensed. The USD figure was
    /// a regional Fed proxy on a different scale, and no free equivalent exists
    /// for the other six currencies.</item>
    /// <item><b>RETAIL</b> — never sourced beyond USD; a factor present on one
    /// side of a pair cannot form a differential.</item>
    /// </list>
    ///
    /// COT's weight (10) is deliberately junior to every macro factor: it is a
    /// positioning echo of the same story rates and inflation tell, not an
    /// independent driver, and it whipsaws — specs flip weekly, policy does not.
    /// The weight came from RATE (34→30), CPI (24→22) and LABOUR (21→19), whose
    /// relative order is unchanged.
    ///
    /// Real policy rate (nominal minus inflation) is deliberately NOT a factor.
    /// With RATE and CPI both weighted it is a linear combination of the two and
    /// adds no independent information to the aggregate — it would only count
    /// inflation twice with opposite signs. It is surfaced as context instead.
    ///
    /// <para><b>v7 (2026-08-14) — GDP returns, CLAIMS arrives.</b></para>
    ///
    /// <b>GDP.</b> Two reasons kept it retired; one is now false and the other
    /// was never disqualifying.
    /// <list type="bullet">
    /// <item>"Never sourced beyond USD" — fixed. The OECD's quarterly national
    /// accounts carry all seven others under one dataflow, probed live and
    /// cross-checked against Eurostat for the euro area.</item>
    /// <item>"Quarterly, so it can never reach the 12 readings the level
    /// component needs inside the load window" — this was true of a 500-day
    /// window. The history lookback is 1825 days, which is 20 quarters, so the
    /// level component engages with eight to spare. The stale comment is
    /// corrected rather than deleted because it is the reason the factor sat out
    /// four versions.</item>
    /// </list>
    /// What remains true is that GDP is three months old by construction, which
    /// is why its weight (8) is junior to every monthly factor. It is the slowest
    /// input in the model and is priced accordingly.
    ///
    /// <b>CLAIMS.</b> The mirror case: the FASTEST input, weekly, and the only
    /// factor that can move between two monthly prints. UsdScoped, because
    /// initial claims exist for the United States alone — there is no
    /// differential to form, and pretending otherwise would score a pair off one
    /// leg. Weight is small (3-5) for a reason that is not staleness: it is a
    /// noisy series, and it partly restates what LABOUR already says. It earns
    /// its place by being early, not by being independent.
    ///
    /// PMI and RETAIL stay retired. PMI because ISM and S&amp;P Global are
    /// licensed and no free equivalent covers the other seven; RETAIL because the
    /// OECD's turnover series is missing Australia outright, and a differential
    /// with a hole in it is worse than no factor.
    ///
    /// Every weight below still sums to exactly 100 per market; the additions
    /// came proportionally out of the incumbents without reordering any of them.
    /// </summary>
    public static List<ScoringProfile> Profiles(DateTimeOffset asOf) =>
    [
        // v5 adds TREND at 12 — the largest non-macro weight but still junior to
        // every macro pillar. Macro says where price SHOULD go; trend reports
        // where it IS going; when they disagree the score should lean macro,
        // because that disagreement is exactly the setup this product exists to
        // surface.
        P(Market.Forex, "Forex Core", asOf,
            (FactorCodes.Rate, 25m, 1), (FactorCodes.Cpi, 18m, 1), (FactorCodes.Labour, 15m, 1),
            (FactorCodes.Trend, 11m, 1), (FactorCodes.Gdp, 8m, 1), (FactorCodes.Cot, 8m, 1),
            (FactorCodes.Dxy, 7m, 1), (FactorCodes.Yield, 5m, 1), (FactorCodes.Claims, 3m, 1)),

        // Gold has no labour row, as in v1: it is not scored against another
        // economy, so a domestic employment reading has no counterpart. COT
        // arrived in v4 as the COMEX gold contract itself — an asset-level
        // reading, not the currency differential, which here would have reduced
        // to the USD leg DXY already carries.
        // TREND arrived for metals in v6 through the accumulating gold feed. In
        // production the factor reads "unavailable" (coverage 0.90) until
        // fourteen closes have banked — an honest gap that closes by itself,
        // like NZD labour's.
        // No GDP row: gold is not scored against another economy, so there is no
        // growth differential — the same reason it carries no LABOUR. CLAIMS is
        // different and does belong: it is USD-scoped, and gold's entire
        // macro story runs through the dollar.
        P(Market.Metals, "Metals Core", asOf,
            (FactorCodes.Yield, 23m, 1), (FactorCodes.Dxy, 23m, 1), (FactorCodes.Rate, 21m, 1),
            (FactorCodes.Cpi, 10m, 1), (FactorCodes.Cot, 9m, 1), (FactorCodes.Trend, 9m, 1),
            (FactorCodes.Claims, 5m, 1)),

        // No DXY row: scoring the dollar index by the dollar index is circular.
        // COT is NOT circular here, and is in fact at its cleanest: the ICE
        // dollar index contract is speculators' direct bet on this exact asset,
        // with no differential to dilute it.
        P(Market.DollarIndex, "Dollar Index Core", asOf,
            (FactorCodes.Rate, 32m, 1), (FactorCodes.Cpi, 20m, 1), (FactorCodes.Labour, 18m, 1),
            (FactorCodes.Cot, 8m, 1), (FactorCodes.Yield, 9m, 1), (FactorCodes.Gdp, 8m, 1),
            (FactorCodes.Claims, 5m, 1)),

        // Polarity earns its keep here: tighter policy and higher real yields are
        // bearish for equities, which no pure currency mapping can express.
        // Labour stays positive — a strong economy supports earnings. COT (v4)
        // is the CME Nasdaq mini's own positioning, polarity +1: specs net long
        // the index is bullish the index, no inversion involved.
        // TREND polarity +1: the closes are the index's own, no inversion.
        // Metals and DollarIndex carry no TREND row — FRED's LBMA gold series
        // were withdrawn and the Fed broad index ships weekly; a trend factor
        // that is structurally a week old would whipsaw on stale data.
        // GDP polarity +1: growth supports earnings, unlike rates and inflation.
        // CLAIMS +1 as well, and the double inversion is worth stating — the
        // indicator's own CurrencyDirection (-1) already turns falling claims
        // into a positive reading, so a -1 here would say "a strong US labour
        // market is bearish for US equities", which is a Fed-reaction argument
        // this model does not make anywhere else.
        P(Market.Indices, "Index Core", asOf,
            (FactorCodes.Yield, 26m, -1), (FactorCodes.Rate, 25m, -1), (FactorCodes.Cpi, 11m, -1),
            (FactorCodes.Labour, 6m, 1), (FactorCodes.Dxy, 4m, -1), (FactorCodes.Cot, 8m, 1),
            (FactorCodes.Trend, 11m, 1), (FactorCodes.Gdp, 6m, 1), (FactorCodes.Claims, 3m, 1))
    ];

    private static ScoringProfile P(Market market, string name, DateTimeOffset asOf,
        params (string Factor, decimal Weight, short Polarity)[] weights)
    {
        var profile = new ScoringProfile
        {
            Id = Id($"profile:{market}:{ProfileVersion}"),
            Name = name,
            Market = market,
            Version = ProfileVersion,
            IsActive = true,
            BullishThreshold = 65m,
            BearishThreshold = 35m,
            MinCoverage = 0.60m,
            CreatedAt = asOf,
            Description = L($"{name} v1", $"{name} v1")
        };

        foreach (var (factor, weight, polarity) in weights)
        {
            profile.Weights.Add(new ProfileWeight
            {
                Id = Id($"weight:{market}:{ProfileVersion}:{factor}"),
                ProfileId = profile.Id,
                FactorCode = factor,
                Weight = weight,
                Polarity = polarity,
                IsEnabled = true
            });
        }

        return profile;
    }

    /// <summary>(currency, actual, forecast, previous) — null actual means "not yet printed".</summary>
    private static readonly (string Code, (string Cur, decimal? A, decimal? F, decimal? P)[] Rows)[] ReleaseTable =
    [
        ("POLICY_RATE",
        [
            ("USD", 3.00m, 3.00m, 3.25m), ("EUR", 4.00m, 3.75m, 3.75m),
            ("GBP", 4.25m, 4.25m, 4.25m), ("JPY", 1.25m, 1.00m, 1.00m),
            ("AUD", 3.85m, 3.85m, 3.85m), ("CHF", 0.50m, 0.50m, 0.75m),
            ("CAD", 2.50m, 2.50m, 2.75m), ("NZD", 3.00m, 3.00m, 3.25m)
        ]),
        ("CPI_YOY",
        [
            ("USD", 2.7m, 2.8m, 3.0m), ("EUR", 2.4m, 2.1m, 2.2m),
            ("GBP", 3.6m, 3.3m, 3.4m), ("JPY", 2.9m, 2.9m, 2.8m),
            ("AUD", 2.5m, 2.7m, 2.8m), ("CHF", 0.4m, 0.6m, 0.7m),
            ("CAD", 1.9m, 1.9m, 2.0m), ("NZD", null, 2.2m, 2.3m)
        ]),
        // Printed as of profile v7, which scores GDP again. The figures are the
        // magnitudes the real OECD dataflow returns — quarter-on-quarter percent
        // in tenths, not the annualised rates US commentary quotes.
        //
        // NZD stays unprinted on purpose: it is this fixture's designated
        // partial-coverage currency, and a gap that only ever appears in CPI
        // would stop testing what happens when a SECOND factor goes missing on
        // the same currency.
        ("GDP_QOQ",
        [
            ("USD", 0.4m, 0.3m, 0.2m), ("EUR", 0.4m, 0.3m, 0.0m),
            ("GBP", 0.6m, 0.4m, 0.3m), ("JPY", 0.5m, 0.3m, 0.1m),
            ("AUD", 0.3m, 0.4m, 0.5m), ("CHF", 0.7m, 0.4m, 0.3m),
            ("CAD", 0.8m, 0.5m, 0.4m), ("NZD", null, 0.2m, 0.2m)
        ]),
        // USD only — the factor is UsdScoped and no other country publishes it.
        // 199 falling from 205 thousand: a tightening labour market, which the
        // indicator's CurrencyDirection (-1) turns into dollar strength.
        ("JOBLESS_CLAIMS", [("USD", 199m, null, 205m)]),
        ("PMI_MFG",
        [
            ("USD", 46.8m, 49.0m, 48.6m), ("EUR", 51.8m, 50.9m, 50.4m),
            ("GBP", 50.2m, 50.4m, 50.1m), ("JPY", 49.9m, 49.1m, 48.8m),
            ("AUD", 50.6m, 50.5m, 50.2m), ("CHF", 48.9m, 49.2m, 48.5m),
            ("CAD", 47.5m, 48.8m, 48.3m), ("NZD", null, 49.5m, 49.2m)
        ]),
        ("NFP", [("USD", 185m, 145m, 158m)]),
        ("EMPLOY_CHANGE",
        [
            ("EUR", 21m, 20m, 24m), ("AUD", 34m, 18m, 22m), ("CAD", -8m, 12m, 15m)
        ]),
        // USD is here as well as in NFP: profile v2 scores every currency on the
        // unemployment rate, so a fixture without a USD rate would leave the
        // labour factor unavailable on every pair and untested.
        ("UNEMPLOYMENT",
        [
            ("USD", 4.2m, 4.1m, 4.1m),
            ("GBP", 4.6m, 4.4m, 4.4m), ("JPY", 2.3m, 2.5m, 2.5m),
            ("CHF", 2.8m, 2.8m, 2.7m), ("NZD", 4.9m, 4.9m, 4.8m)
        ]),
        ("RETAIL_MOM",
        [
            ("USD", 0.6m, 0.4m, 0.3m), ("EUR", -0.1m, 0.2m, 0.1m),
            ("GBP", 0.8m, 0.3m, 0.2m), ("JPY", 0.2m, 0.2m, 0.3m),
            ("AUD", 0.5m, 0.3m, 0.2m), ("CHF", 0.1m, 0.1m, 0.2m),
            ("CAD", -0.4m, 0.1m, 0.2m), ("NZD", null, 0.2m, 0.1m)
        ]),
        // No forecast: positioning is scored against the previous print, which
        // the normalizer's fallback handles and the explanation discloses.
        ("COT_NET",
        [
            ("USD", -12.4m, null, -6.1m), ("EUR", 48.2m, null, 39.7m),
            ("GBP", 31.5m, null, 24.9m), ("JPY", 62.8m, null, 41.3m),
            ("AUD", 3.1m, null, 2.4m), ("CHF", -18.6m, null, -14.2m),
            ("CAD", -22.4m, null, -19.8m), ("NZD", -1.2m, null, 0.6m),
            // Asset-level contracts, keyed by symbol rather than currency:
            // gold via COMEX, Nasdaq via the CME mini.
            ("XAUUSD", 186.3m, null, 171.8m), ("NASDAQ", -14.6m, null, -8.9m),
            // Silver is a fraction of gold's contract count — the normalizer
            // ranks each market against its OWN history, so the scales never
            // meet and do not need to.
            ("XAGUSD", 23.6m, null, 19.4m),
            ("SPX", -15.7m, null, -11.2m)
        ]),
        // Daily closes for the trend factor, keyed by symbol. The stated
        // actual/previous fix the newest two closes; the generated scatter
        // supplies the rest of the 14-day window.
        ("TREND",
        [
            ("EURUSD", 1.0865m, null, 1.0851m), ("GBPUSD", 1.2712m, null, 1.2745m),
            ("USDJPY", 152.40m, null, 151.80m), ("AUDUSD", 0.6588m, null, 0.6601m),
            ("NZDUSD", 0.5879m, null, 0.5866m), ("USDCAD", 1.3684m, null, 1.3702m),
            ("USDCHF", 0.8081m, null, 0.8069m), ("NASDAQ", 29722m, null, 29510m),
            ("XAUUSD", 2412.5m, null, 2398.2m),
            // Rising, unlike gold: the fixture stages the two metals pulling
            // apart so a shared Metals profile cannot be mistaken for a shared
            // score.
            ("XAGUSD", 28.44m, null, 28.10m),
            ("SPX", 5180m, null, 5164m)
        ])
    ];

    /// <summary>
    /// Enough readings for the v2.0.0 level component to engage — below
    /// LevelTrendNormalizer.MinimumHistory the fixture would only ever exercise
    /// the direction half of the normalizer.
    /// </summary>
    private const int HistoryPeriods = 24;

    /// <summary>Deterministic: golden-file tests assert exact scores.</summary>
    private static double Noise(string key, int index)
    {
        unchecked
        {
            var h = 2166136261u;
            foreach (var c in key) h = (h ^ c) * 16777619u;
            h = (h ^ (uint)index) * 16777619u;
            return (h % 1000u) / 1000.0;
        }
    }

    private static decimal Amplitude(IndicatorUnit unit) => unit switch
    {
        IndicatorUnit.Thousands => 40m,
        IndicatorUnit.Index => 1.5m,
        _ => 0.30m
    };

    public static List<IndicatorRelease> Releases(List<Indicator> indicators, DateTimeOffset asOf)
    {
        var byCode = indicators.ToDictionary(i => i.Code, StringComparer.Ordinal);
        var period = DateOnly.FromDateTime(asOf.UtcDateTime).AddMonths(-1);
        var releases = new List<IndicatorRelease>();
        var offset = 2;

        foreach (var (code, rows) in ReleaseTable)
        {
            var indicator = byCode[code];
            foreach (var (currency, actual, forecast, previous) in rows)
            {
                // Scatter around the current level rather than a cumulative walk:
                // a drifting walk wanders into implausible territory over 24
                // periods and makes the level percentile meaningless.
                //
                // Critically, the two most recent readings are the fixture's own
                // stated values. History supplies the LEVEL component; the stated
                // actual/previous still supply DIRECTION, so the documented
                // scenario ("the Fed cut 25bp") survives intact.
                var walk = new decimal[HistoryPeriods];
                if (actual is { } current)
                {
                    walk[^1] = current;
                    walk[^2] = previous ?? current;

                    var amp = Amplitude(indicator.Unit);
                    for (var i = 0; i < HistoryPeriods - 2; i++)
                    {
                        var offsetFromLevel = (decimal)(Noise($"{code}:{currency}", i) - 0.5) * amp * 4m;
                        walk[i] = Math.Round(current + offsetFromLevel, 4);
                    }

                    for (var i = 0; i < HistoryPeriods - 1; i++)
                    {
                        releases.Add(new IndicatorRelease
                        {
                            Id = Id($"release:{code}:{currency}:h{i}"),
                            IndicatorId = indicator.Id,
                            CurrencyCode = currency,
                            Period = period.AddMonths(-(HistoryPeriods - 1 - i)),
                            Actual = walk[i],
                            Forecast = i > 0 ? walk[i - 1] : null,
                            Previous = i > 0 ? walk[i - 1] : null,
                            Revision = 0,
                            Source = DataSource.Manual,
                            SourceRef = "seed-history",
                            ReleasedAt = asOf.AddMonths(-(HistoryPeriods - 1 - i)).AddHours(-offset),
                            ImportedAt = asOf
                        });
                    }
                }

                releases.Add(new IndicatorRelease
                {
                    Id = Id($"release:{code}:{currency}"),
                    IndicatorId = indicator.Id,
                    CurrencyCode = currency,
                    Period = period,
                    Actual = actual,
                    Forecast = forecast,
                    // The fixture's own stated previous, untouched by the
                    // generated history.
                    Previous = previous,
                    Revision = 0,
                    Source = DataSource.Manual,
                    SourceRef = "seed",
                    ReleasedAt = asOf.AddHours(-offset),
                    ImportedAt = asOf
                });

                // Next period, scheduled but not yet printed. A real calendar is
                // mostly forward-looking, and the engine must ignore these — they
                // are excluded by ReleasedAt > asOf, and by the Actual-first
                // ordering in ScoringDataLoader once their time passes.
                releases.Add(new IndicatorRelease
                {
                    Id = Id($"release:{code}:{currency}:next"),
                    IndicatorId = indicator.Id,
                    CurrencyCode = currency,
                    Period = period.AddMonths(1),
                    Actual = null,
                    Forecast = actual ?? forecast,
                    Previous = actual ?? previous,
                    Revision = 0,
                    Source = DataSource.Manual,
                    SourceRef = "seed",
                    ReleasedAt = asOf.AddHours(offset * 2),
                    ImportedAt = asOf
                });

                offset += 1;
            }
        }

        return releases;
    }

    /// <summary>
    /// A linear ramp with the newest value planted at a chosen percentile, so the
    /// PercentileNormalizer lands on a known bucket. Deliberately not random:
    /// the golden-file tests assert exact scores.
    /// </summary>
    public static List<SeriesObservation> Observations(List<MarketSeries> series, DateTimeOffset asOf)
    {
        var observations = new List<SeriesObservation>();

        foreach (var s in series)
        {
            var (low, high, latest) = s.Code switch
            {
                "DXY" => (94.00m, 110.00m, 96.42m),
                _ => (0.80m, 2.60m, 1.12m)
            };

            const int history = 251;
            var step = (high - low) / (history - 1);

            for (var i = 0; i < history; i++)
            {
                observations.Add(new SeriesObservation
                {
                    Id = Id($"obs:{s.Code}:{i}"),
                    SeriesId = s.Id,
                    ObservedAt = asOf.AddDays(-(history - i)),
                    Value = low + step * i,
                    Source = DataSource.Manual
                });
            }

            observations.Add(new SeriesObservation
            {
                Id = Id($"obs:{s.Code}:latest"),
                SeriesId = s.Id,
                ObservedAt = asOf.AddHours(-1),
                Value = latest,
                Source = DataSource.Manual
            });
        }

        return observations;
    }
}
