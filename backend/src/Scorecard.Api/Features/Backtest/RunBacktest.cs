using Microsoft.EntityFrameworkCore;
using Scorecard.Api.Domain;
using Scorecard.Api.Infrastructure.Database;
using Scorecard.Api.Scoring;
using Scorecard.Api.Scoring.Contributors;
using Scorecard.Api.Shared;

namespace Scorecard.Api.Features.Backtest;

public sealed record BacktestAssetResult(string Symbol, HitRate Baseline);

public sealed record WeightExperiment(
    string FactorCode,
    /// <summary>Multiplier applied to the factor's weight: 1.3 = +30%, 0.7 = −30%, 0 = removed.</summary>
    decimal Scale,
    HitRate Result,
    /// <summary>Experiment hit rate minus baseline, in percentage points. Null if either is below sample.</summary>
    decimal? DeltaPp);

public sealed record BacktestMarketResult(
    Market Market,
    string ProfileName,
    int ProfileVersion,
    DateOnly From,
    DateOnly To,
    /// <summary>Factors the run actually scored — the experiment space.</summary>
    IReadOnlyList<string> Factors,
    HitRate Baseline,
    IReadOnlyList<BacktestAssetResult> Assets,
    IReadOnlyList<WeightExperiment> Experiments,
    /// <summary>
    /// Every baseline (score, forward-return) point, when the caller asked for
    /// them. Null otherwise — twelve assets over thirty years is thousands of
    /// rows nobody should pay for by default. Exists for calibration analysis:
    /// "does distance from neutral predict the hit rate", which aggregates
    /// cannot answer.
    /// </summary>
    IReadOnlyList<BacktestPoint>? Points = null);

public sealed record BacktestResponse(
    DateOnly From,
    DateOnly To,
    int Months,
    /// <summary>Only factors with real (non-fixture) data inside the window were scored.</summary>
    IReadOnlyList<string> FactorsIncluded,
    IReadOnlyList<string> FactorsExcluded,
    IReadOnlyList<BacktestMarketResult> Markets,
    DateTimeOffset RanAt);

/// <summary>
/// Replays the scoring engine month by month and asks one question: when the
/// score leaned one way, did the next month go that way?
///
/// This is NOT a trading strategy backtest. No positions, no costs, no sizing.
/// It measures whether the weights point in the right direction, which is the
/// only claim the product makes about them.
///
/// It reuses the live engine rather than reimplementing it — the same
/// <see cref="ScoringDataLoader.Project"/>, the same contributors, the same
/// strategy — called with an <c>asOf</c> in the past. The loader already
/// filters on <c>ReleasedAt &lt;= asOf</c>, so each month scores only on what
/// had been published by then. That is what makes the result free of
/// look-ahead without a second implementation to keep honest.
/// </summary>
public sealed class RunBacktestHandler(
    AppDbContext db,
    IEnumerable<IScoreContributor> contributors,
    ILogger<RunBacktestHandler> logger)
{
    /// <summary>Month-end closes are the price series; the MONTHLY_CLOSE indicator carries them.</summary>
    private const string CloseIndicator = "MONTHLY_CLOSE";

    public Task<BacktestResponse> HandleAsync(
        DateOnly from, DateOnly to, IReadOnlyList<string>? onlyFactors, CancellationToken ct) =>
        HandleAsync(from, to, onlyFactors, collectPoints: false, ct);

    public async Task<BacktestResponse> HandleAsync(
        DateOnly from, DateOnly to, IReadOnlyList<string>? onlyFactors, bool collectPoints, CancellationToken ct)
    {
        // Everything, once. The loader's own LoadAsync windows to ~5 years
        // behind a single asOf; a replay over thirty needs the whole table, and
        // re-querying per month would be 360 round trips of the same rows.
        var factors = await db.Factors.AsNoTracking().ToListAsync(ct);
        var assets = await db.Assets.AsNoTracking().Include(a => a.Exposures).Where(a => a.IsActive).ToListAsync(ct);
        var profiles = await db.ScoringProfiles.AsNoTracking().Include(p => p.Weights).Where(p => p.IsActive).ToListAsync(ct);
        var indicators = await db.Indicators.AsNoTracking().ToListAsync(ct);
        var series = await db.MarketSeries.AsNoTracking().ToListAsync(ct);
        var policies = await db.CurrencyPolicies.AsNoTracking().ToListAsync(ct);

        // Real rows only. Fixture rows are stamped at seed time and would let a
        // factor look covered across years it was never actually observed in.
        var releases = await db.IndicatorReleases.AsNoTracking()
            .Where(r => r.Source != DataSource.Manual && r.Actual != null)
            .ToListAsync(ct);
        var observations = await db.SeriesObservations.AsNoTracking()
            .Where(o => o.Source != DataSource.Manual)
            .ToListAsync(ct);

        var closeIndicatorId = indicators.Single(i => i.Code == CloseIndicator).Id;

        // (symbol, month-start) → close. Keyed by period, which is the first of
        // the month, so "this month" and "next month" are AddMonths apart.
        var closes = releases
            .Where(r => r.IndicatorId == closeIndicatorId)
            .GroupBy(r => (r.CurrencyCode, Month: new DateOnly(r.Period.Year, r.Period.Month, 1)))
            .ToDictionary(g => g.Key, g => g.OrderByDescending(r => r.Revision).First().Actual!.Value);

        // Which factors have real data inside the window at all. A factor absent
        // for the whole span is dropped from every profile up front, so it does
        // not sit as "unavailable" and drag coverage below the floor on months it
        // could never have scored.
        var factorById = indicators.ToDictionary(i => i.Id, i => i.FactorCode);
        var presentFactors = releases
            .Where(r => r.Period >= from.AddYears(-6) && r.Period <= to)
            .Select(r => factorById[r.IndicatorId])
            .Concat(observations.Where(o => o.ObservedAt.Date >= from.ToDateTime(TimeOnly.MinValue).AddYears(-2))
                .Select(o => series.First(s => s.Id == o.SeriesId).FactorCode))
            .ToHashSet(StringComparer.Ordinal);

        var allProfileFactors = profiles.SelectMany(p => p.Weights).Select(w => w.FactorCode).Distinct().ToList();
        var included = allProfileFactors.Where(presentFactors.Contains).ToList();
        if (onlyFactors is { Count: > 0 })
            included = included.Where(onlyFactors.Contains).ToList();
        var excluded = allProfileFactors.Except(included).OrderBy(f => f).ToList();

        var strategy = new MacroScoringStrategy(contributors);
        var months = MonthEnds(from, to).ToList();

        var marketResults = new List<BacktestMarketResult>();

        foreach (var profile in profiles.OrderBy(p => p.Market))
        {
            var baselineProfile = Restrict(profile, included);
            if (baselineProfile.Weights.Count == 0) continue;

            var marketAssets = assets.Where(a => a.Market == profile.Market).ToList();
            if (marketAssets.Count == 0) continue;

            var baselinePoints = Replay(
                baselineProfile, marketAssets, months, closes,
                factors, indicators, releases, series, observations, policies, strategy);

            var baseline = BacktestMath.Evaluate(baselinePoints);

            var perAsset = marketAssets
                .Select(a => new BacktestAssetResult(
                    a.Symbol, BacktestMath.Evaluate(baselinePoints.Where(p => p.Symbol == a.Symbol))))
                .ToList();

            var experiments = new List<WeightExperiment>();
            var scales = new[] { 1.3m, 0.7m, 0m };

            foreach (var code in baselineProfile.Weights.Select(w => w.FactorCode))
            {
                foreach (var scale in scales)
                {
                    var variant = BacktestMath.WithWeightScaled(baselineProfile, code, scale);
                    var points = Replay(
                        variant, marketAssets, months, closes,
                        factors, indicators, releases, series, observations, policies, strategy);
                    var result = BacktestMath.Evaluate(points);

                    decimal? delta = baseline.Rate is { } b && result.Rate is { } r
                        ? Math.Round((r - b) * 100m, 2)
                        : null;

                    experiments.Add(new WeightExperiment(code, scale, result, delta));
                }
            }

            marketResults.Add(new BacktestMarketResult(
                profile.Market, profile.Name, profile.Version, from, to,
                baselineProfile.Weights.Select(w => w.FactorCode).ToList(),
                baseline, perAsset, experiments,
                collectPoints ? baselinePoints : null));

            logger.LogInformation(
                "Backtest {Market} v{Version}: {Obs} obs, hit {Rate}, IC {Ic}",
                profile.Market, profile.Version, baseline.Observations, baseline.Rate, baseline.Ic);
        }

        return new BacktestResponse(from, to, months.Count, included, excluded, marketResults, DateTimeOffset.UtcNow);
    }

    /// <summary>
    /// The engine, month by month. Each asOf is the last instant of a month; the
    /// forward return is that month's close to the next month's close.
    /// </summary>
    private static List<BacktestPoint> Replay(
        ScoringProfile profile,
        IReadOnlyList<Asset> marketAssets,
        IReadOnlyList<DateOnly> monthEnds,
        IReadOnlyDictionary<(string, DateOnly), decimal> closes,
        List<Factor> factors, List<Indicator> indicators, List<IndicatorRelease> releases,
        List<MarketSeries> series, List<SeriesObservation> observations, List<CurrencyPolicy> policies,
        IScoringStrategy strategy)
    {
        var points = new List<BacktestPoint>();

        foreach (var monthEnd in monthEnds)
        {
            var asOf = new DateTimeOffset(monthEnd.ToDateTime(new TimeOnly(23, 59, 59)), TimeSpan.Zero);

            // One projection per month, shared by every asset in the market. It
            // is the live loader's own function, so the release picked for any
            // (factor, currency) is exactly what production would have picked
            // on that date.
            var data = ScoringDataLoader.Project(
                factors, marketAssets, [profile], indicators, releases, series, observations, policies, asOf);

            var thisMonth = new DateOnly(monthEnd.Year, monthEnd.Month, 1);
            var nextMonth = thisMonth.AddMonths(1);

            foreach (var asset in marketAssets)
            {
                var context = ScoringDataLoader.BuildContext(data, asset, profile, asOf);
                var result = strategy.Score(context);

                // Insufficient coverage is a non-call, not a wrong call.
                if (!result.IsSufficient) continue;

                closes.TryGetValue((asset.Symbol, thisMonth), out var c0);
                var hasC0 = closes.ContainsKey((asset.Symbol, thisMonth));
                closes.TryGetValue((asset.Symbol, nextMonth), out var c1);
                var hasC1 = closes.ContainsKey((asset.Symbol, nextMonth));

                points.Add(new BacktestPoint(
                    asset.Symbol, monthEnd, result.Score, result.Coverage,
                    BacktestMath.ForwardReturn(hasC0 ? c0 : null, hasC1 ? c1 : null)));
            }
        }

        return points;
    }

    /// <summary>Drops factors that have no data in the window, renormalising the rest to 100.</summary>
    private static ScoringProfile Restrict(ScoringProfile profile, IReadOnlyList<string> included)
    {
        var result = profile;
        foreach (var w in profile.Weights.Where(w => !included.Contains(w.FactorCode)).ToList())
            result = BacktestMath.WithoutFactor(result, w.FactorCode);
        return result;
    }

    private static IEnumerable<DateOnly> MonthEnds(DateOnly from, DateOnly to)
    {
        var cursor = new DateOnly(from.Year, from.Month, 1).AddMonths(1).AddDays(-1);
        while (cursor <= to)
        {
            yield return cursor;
            cursor = new DateOnly(cursor.Year, cursor.Month, 1).AddMonths(2).AddDays(-1);
        }
    }
}

public sealed class RunBacktestEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/api/v1/admin/backtest", async (
                RunBacktestHandler handler,
                DateOnly? from, DateOnly? to, string? factors, bool? points,
                CancellationToken ct) =>
            {
                var start = from ?? new DateOnly(1997, 1, 1);
                var end = to ?? DateOnly.FromDateTime(DateTime.UtcNow).AddMonths(-1);
                var only = string.IsNullOrWhiteSpace(factors)
                    ? null
                    : factors.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

                return Results.Ok(await handler.HandleAsync(start, end, only, points ?? false, ct));
            })
            .WithName("RunBacktest")
            .WithTags("Admin")
            .Produces<BacktestResponse>();
}
