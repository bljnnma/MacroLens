using Microsoft.EntityFrameworkCore;
using Scorecard.Api.Infrastructure.Database;
using Scorecard.Api.Scoring.Contributors;
using Scorecard.Api.Shared;

namespace Scorecard.Api.Features.Positioning;

/// <summary>One calendar month's record. Every field is a count or an average of real months.</summary>
public sealed record SeasonalMonthDto(
    int Month,
    /// <summary>Mean monthly return over the WHOLE history, percent.</summary>
    decimal AllAverage,
    int AllPositive,
    int AllCount,
    /// <summary>
    /// Mean over the trailing ten occurrences, percent. Null when fewer exist.
    /// Shown beside the full-history figure rather than instead of it: when the
    /// two disagree, the pattern is an artefact of the window, and that
    /// disagreement is the most useful thing on the chart.
    /// </summary>
    decimal? RecentAverage,
    int? RecentPositive,
    int? RecentCount,
    /// <summary>Standard deviation of the full history, percent — the noise the mean sits inside.</summary>
    decimal AllStdDev,
    /// <summary>This calendar year's actual return for the month, if it has closed.</summary>
    decimal? ThisYear);

public sealed record SeasonalityDto(
    string Symbol,
    int Year,
    /// <summary>Monthly returns behind the statistics — the sample size, stated.</summary>
    int SampleMonths,
    int FirstYear,
    string? Source,
    IReadOnlyList<SeasonalMonthDto> Months);

public sealed record SeasonalitySummaryDto(
    string Symbol,
    int SampleMonths,
    /// <summary>
    /// Months whose direction held in at least SeasonalityMath.ReliableHitRate
    /// of years across the FULL history. Usually few, which is the finding.
    /// </summary>
    int ReliableMonths);

public sealed record SeasonalityListDto(IReadOnlyList<SeasonalitySummaryDto> Assets);

/// <summary>
/// Seasonal statistics, pure. Nothing here feeds a score — see FactorCodes.Season
/// for why a calendar regularity is displayed but never weighted.
/// </summary>
public static class SeasonalityMath
{
    /// <summary>The trailing window the rest of the industry quotes.</summary>
    public const int RecentYears = 10;

    /// <summary>
    /// Below this share of years agreeing on direction, a month is a coin flip
    /// dressed as a pattern. Gold clears it in exactly one month out of twelve.
    /// </summary>
    public const decimal ReliableHitRate = 0.70m;

    /// <summary>Fewer occurrences than this and a hit rate is not worth printing.</summary>
    public const int MinimumYears = 8;

    public sealed record MonthlyReturn(int Year, int Month, decimal Percent);

    /// <summary>
    /// Month-over-month percent change. Consecutive PERIODS are required — a gap
    /// in the series would otherwise be silently reported as one month's move
    /// when it actually spans several.
    /// </summary>
    public static List<MonthlyReturn> Returns(IReadOnlyList<(DateOnly Period, decimal Close)> closes)
    {
        var result = new List<MonthlyReturn>();

        for (var i = 1; i < closes.Count; i++)
        {
            var (period, close) = closes[i];
            var (priorPeriod, priorClose) = closes[i - 1];

            if (priorClose <= 0m) continue;

            var monthsApart = (period.Year - priorPeriod.Year) * 12 + period.Month - priorPeriod.Month;
            if (monthsApart != 1) continue;

            result.Add(new MonthlyReturn(
                period.Year, period.Month,
                Math.Round((close / priorClose - 1m) * 100m, 4)));
        }

        return result;
    }

    public static List<SeasonalMonthDto> Summarise(IReadOnlyList<MonthlyReturn> returns, int thisYear)
    {
        var months = new List<SeasonalMonthDto>(12);

        for (var month = 1; month <= 12; month++)
        {
            // This year is excluded from the history it gets compared against;
            // otherwise "is this year following the pattern" is partly asking
            // whether this year follows itself.
            var history = returns.Where(r => r.Month == month && r.Year < thisYear)
                .OrderBy(r => r.Year)
                .ToList();

            var recent = history.Count >= MinimumYears
                ? history.TakeLast(RecentYears).ToList()
                : null;

            months.Add(new SeasonalMonthDto(
                month,
                Average(history),
                history.Count(r => r.Percent > 0m),
                history.Count,
                recent is null ? null : Average(recent),
                recent?.Count(r => r.Percent > 0m),
                recent?.Count,
                StdDev(history),
                returns.FirstOrDefault(r => r.Month == month && r.Year == thisYear)?.Percent));
        }

        return months;
    }

    /// <summary>
    /// A month counts as reliable only when enough years exist AND the direction
    /// held in most of them. The size of the average is deliberately not part of
    /// the test: a large mean built from one outlier year is exactly what a hit
    /// rate exists to expose.
    /// </summary>
    public static bool IsReliable(SeasonalMonthDto month) =>
        month.AllCount >= MinimumYears
        && Math.Max(month.AllPositive, month.AllCount - month.AllPositive)
           >= ReliableHitRate * month.AllCount;

    private static decimal Average(IReadOnlyList<MonthlyReturn> rows) =>
        rows.Count == 0 ? 0m : Math.Round(rows.Average(r => r.Percent), 2);

    private static decimal StdDev(IReadOnlyList<MonthlyReturn> rows)
    {
        if (rows.Count < 2) return 0m;

        var mean = rows.Average(r => r.Percent);
        var variance = rows.Sum(r => (r.Percent - mean) * (r.Percent - mean)) / rows.Count;
        return Math.Round((decimal)Math.Sqrt((double)variance), 2);
    }
}

public sealed class GetSeasonalityHandler(AppDbContext db)
{
    public async Task<SeasonalityListDto> HandleAsync(int thisYear, CancellationToken ct)
    {
        var all = await LoadAsync(null, ct);

        var assets = all
            .Select(pair =>
            {
                var returns = SeasonalityMath.Returns(pair.Value);
                var months = SeasonalityMath.Summarise(returns, thisYear);

                return new SeasonalitySummaryDto(
                    pair.Key,
                    returns.Count,
                    months.Count(SeasonalityMath.IsReliable));
            })
            .OrderByDescending(a => a.ReliableMonths)
            .ThenBy(a => a.Symbol, StringComparer.Ordinal)
            .ToList();

        return new SeasonalityListDto(assets);
    }

    public async Task<SeasonalityDto?> HandleDetailAsync(string symbol, int thisYear, CancellationToken ct)
    {
        var code = symbol.ToUpperInvariant();
        var loaded = await LoadAsync(code, ct);
        if (!loaded.TryGetValue(code, out var closes) || closes.Count < 13) return null;

        var returns = SeasonalityMath.Returns(closes);

        // Projected as two columns and joined in memory: composing the string in
        // the query would push the enum through SQL, where it is an integer and
        // renders as "· 11".
        var mapping = await db.IndicatorSources.AsNoTracking()
            .Where(s => s.Indicator!.FactorCode == FactorCodes.Season && s.CurrencyCode == code)
            .Select(s => new { s.ProviderSeriesId, s.Provider })
            .FirstOrDefaultAsync(ct);

        var source = mapping is null ? null : $"{mapping.ProviderSeriesId} · {mapping.Provider}";

        return new SeasonalityDto(
            code,
            thisYear,
            returns.Count,
            closes[0].Period.Year,
            source,
            SeasonalityMath.Summarise(returns, thisYear));
    }

    private async Task<Dictionary<string, List<(DateOnly Period, decimal Close)>>> LoadAsync(
        string? symbol, CancellationToken ct)
    {
        var query = db.IndicatorReleases
            .AsNoTracking()
            .Where(r => r.Indicator!.FactorCode == FactorCodes.Season && r.Actual != null);

        if (symbol is not null) query = query.Where(r => r.CurrencyCode == symbol);

        var rows = await query
            .OrderBy(r => r.Period)
            .Select(r => new { r.CurrencyCode, r.Period, r.Actual })
            .ToListAsync(ct);

        return rows
            .GroupBy(r => r.CurrencyCode)
            .ToDictionary(g => g.Key, g => g.Select(r => (r.Period, r.Actual!.Value)).ToList());
    }
}

public sealed class GetSeasonalityEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/seasonality", async (GetSeasonalityHandler handler, CancellationToken ct) =>
                Results.Ok(await handler.HandleAsync(DateTime.UtcNow.Year, ct)))
            .WithName("GetSeasonality")
            .WithTags("Seasonality")
            .Produces<SeasonalityListDto>();

        app.MapGet("/api/v1/seasonality/{symbol}", async (
                string symbol, GetSeasonalityHandler handler, CancellationToken ct) =>
            {
                var detail = await handler.HandleDetailAsync(symbol, DateTime.UtcNow.Year, ct);
                return detail is null ? Results.NotFound() : Results.Ok(detail);
            })
            .WithName("GetSeasonalityDetail")
            .WithTags("Seasonality")
            .Produces<SeasonalityDto>();
    }
}
