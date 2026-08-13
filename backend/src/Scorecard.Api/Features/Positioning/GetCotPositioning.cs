using Microsoft.EntityFrameworkCore;
using Scorecard.Api.Domain;
using Scorecard.Api.Infrastructure.Database;
using Scorecard.Api.Scoring.Contributors;
using Scorecard.Api.Shared;

namespace Scorecard.Api.Features.Positioning;

public sealed record CotPointDto(DateOnly Period, decimal Net);

public sealed record CotCurrencyDto(
    string Currency,
    /// <summary>Net non-commercial contracts, thousands. Not comparable across currencies.</summary>
    decimal Net,
    decimal? WeeklyChange,
    /// <summary>Rank of the latest net within this currency's own 3-year window, 0–100. Comparable.</summary>
    decimal Percentile,
    /// <summary>The same −2…+2 the heatmap shows, so the two screens cannot disagree.</summary>
    short? Normalized,
    /// <summary>Crowded: at or beyond the 90th/10th percentile of own history.</summary>
    bool IsExtreme,
    DateOnly ReportDate,
    IReadOnlyList<CotPointDto> History);

public sealed record CotResponse(
    DateOnly? ReportDate,
    DateTimeOffset AsOf,
    IReadOnlyList<CotCurrencyDto> Currencies);

/// <summary>
/// Pure arithmetic for the COT board, separated so it is testable without a
/// database and cannot drift from itself between currencies.
/// </summary>
public static class CotMath
{
    /// <summary>
    /// Weekly reports inside the scoring loader's five-year history window
    /// (1825 days). NOT an independent choice: the first version used three
    /// years, and the board promptly showed gold at the 39th percentile with a
    /// −1 badge while the heatmap's explanation said "52nd percentile" and
    /// scored +1 — same data, different window, visibly contradictory product.
    /// The board must window exactly as the engine does.
    /// </summary>
    public const int PercentileWindow = 261;

    /// <summary>One year of weekly reports — below this the badge is withheld.</summary>
    public const int MinimumWindow = 52;

    public static decimal Percentile(IReadOnlyList<decimal> window)
    {
        if (window.Count == 0) return 0m;
        var latest = window[^1];
        return Math.Round(100m * window.Count(v => v < latest) / window.Count, 0);
    }

    /// <summary>
    /// THE normalizer, not a lookalike. The badge is the same level-plus-
    /// direction reading the scoring engine records for this code's side of a
    /// pair, produced by the same function, so the board and a heatmap cell's
    /// breakdown cannot tell two stories. Null below a year of reports — the
    /// same honesty gate the engine applies elsewhere.
    /// </summary>
    public static short? Band(IReadOnlyList<decimal> window, decimal? previous)
    {
        if (window.Count < MinimumWindow) return null;

        return Scoring.Normalization.LevelTrendNormalizer.Evaluate(
            window[^1], previous, window, currencyDirection: 1, out _);
    }

    public static bool IsExtreme(decimal percentile) => percentile is >= 90m or <= 10m;
}

public sealed class GetCotPositioningHandler(AppDbContext db)
{
    /// <summary>One year of weekly points — enough for the sparkline to show the swing.</summary>
    private const int HistoryPoints = 52;

    public async Task<CotResponse> HandleAsync(CancellationToken ct)
    {
        var rows = await db.IndicatorReleases
            .AsNoTracking()
            .Where(r => r.Indicator!.FactorCode == FactorCodes.Cot)
            .OrderBy(r => r.Period)
            .Select(r => new { r.CurrencyCode, r.Period, r.Actual })
            .ToListAsync(ct);

        var currencies = rows
            .Where(r => r.Actual is not null)
            .GroupBy(r => r.CurrencyCode)
            .Select(group =>
            {
                var series = group.Select(r => (r.Period, Net: r.Actual!.Value)).ToList();
                var window = series.TakeLast(CotMath.PercentileWindow).Select(p => p.Net).ToList();
                var latest = series[^1];
                var previous = series.Count > 1 ? series[^2].Net : (decimal?)null;
                var percentile = CotMath.Percentile(window);

                return new CotCurrencyDto(
                    group.Key,
                    latest.Net,
                    previous is { } p ? latest.Net - p : null,
                    percentile,
                    CotMath.Band(window, previous),
                    CotMath.IsExtreme(percentile),
                    latest.Period,
                    series.TakeLast(HistoryPoints).Select(x => new CotPointDto(x.Period, x.Net)).ToList());
            })
            // Percentile, not net: net contract counts are per-market scales and
            // ranking by them would just rank market size.
            .OrderByDescending(c => c.Percentile)
            .ThenBy(c => c.Currency, StringComparer.Ordinal)
            .ToList();

        return new CotResponse(
            currencies.Count == 0 ? null : currencies.Max(c => c.ReportDate),
            DateTimeOffset.UtcNow,
            currencies);
    }
}

public sealed record CotWeekDto(
    DateOnly ReportDate,
    /// <summary>Non-commercial open longs, in contracts — not thousands.</summary>
    int Long,
    int Short,
    /// <summary>Longs minus shorts, in contracts.</summary>
    int Net,
    /// <summary>Longs as a percentage of non-commercial open interest, or null if there is none.</summary>
    decimal? LongShare,
    decimal? ShortShare,
    int? LongChange,
    int? ShortChange,
    /// <summary>Week-on-week move in the long share, in PERCENTAGE POINTS.</summary>
    decimal? LongShareChange);

/// <summary>
/// The weekly table's arithmetic, kept pure and out of the query so each column
/// is provably a function of the two stored legs and the week before.
/// </summary>
public static class CotWeekMath
{
    /// <summary>
    /// Longs as a share of non-commercial open interest.
    ///
    /// Null rather than 50 when nothing is open: an empty market and an evenly
    /// split one are different facts, and a fabricated midpoint would sit on
    /// the neutral line as if it were a reading.
    /// </summary>
    public static decimal? Share(int part, int total) =>
        total == 0 ? null : Math.Round(100m * part / total, 2);

    /// <summary>Reports must arrive oldest first; deltas read the row before.</summary>
    public static IReadOnlyList<CotWeekDto> Build(IReadOnlyList<CotReport> reports)
    {
        var result = new List<CotWeekDto>(reports.Count);

        for (var i = 0; i < reports.Count; i++)
        {
            var row = reports[i];
            var previous = i > 0 ? reports[i - 1] : null;

            var total = row.NoncommercialLong + row.NoncommercialShort;
            var longShare = Share(row.NoncommercialLong, total);

            decimal? previousLongShare = previous is null
                ? null
                : Share(previous.NoncommercialLong,
                        previous.NoncommercialLong + previous.NoncommercialShort);

            result.Add(new CotWeekDto(
                row.ReportDate,
                row.NoncommercialLong,
                row.NoncommercialShort,
                row.NoncommercialLong - row.NoncommercialShort,
                longShare,
                Share(row.NoncommercialShort, total),
                previous is null ? null : row.NoncommercialLong - previous.NoncommercialLong,
                previous is null ? null : row.NoncommercialShort - previous.NoncommercialShort,
                longShare is null || previousLongShare is null
                    ? null
                    : Math.Round(longShare.Value - previousLongShare.Value, 2)));
        }

        return result;
    }
}

public sealed record CotDetailDto(
    string Code,
    decimal Net,
    decimal? WeeklyChange,
    decimal Percentile,
    short? Normalized,
    bool IsExtreme,
    DateOnly ReportDate,
    /// <summary>Highest and lowest net inside the scoring window, with their dates.</summary>
    CotPointDto WindowHigh,
    CotPointDto WindowLow,
    /// <summary>The full scoring window (up to 5 years), oldest first.</summary>
    IReadOnlyList<CotPointDto> History,
    /// <summary>
    /// The same weeks with both legs intact, oldest first. Empty until the leg
    /// sync has run — the page degrades to the net chart rather than breaking.
    /// </summary>
    IReadOnlyList<CotWeekDto> Weeks);

public sealed class GetCotDetailHandler(AppDbContext db)
{
    public async Task<CotDetailDto?> HandleAsync(string code, CancellationToken ct)
    {
        var rows = await db.IndicatorReleases
            .AsNoTracking()
            .Where(r => r.Indicator!.FactorCode == FactorCodes.Cot
                        && r.CurrencyCode == code.ToUpperInvariant()
                        && r.Actual != null)
            .OrderBy(r => r.Period)
            .Select(r => new { r.Period, r.Actual })
            .ToListAsync(ct);

        if (rows.Count == 0) return null;

        // Windowed by the same count, not by the net series' first date: the
        // two syncs run independently, so pinning the legs to whatever Tuesday
        // the net series happens to start on would drop a week from the table
        // every time one path landed before the other.
        var reports = await db.CotReports
            .AsNoTracking()
            .Where(r => r.Code == code.ToUpperInvariant())
            .OrderByDescending(r => r.ReportDate)
            .Take(CotMath.PercentileWindow)
            .ToListAsync(ct);

        reports.Reverse();

        // The SAME window the board and the scoring engine use — a detail page
        // that recomputed on different data would contradict the card that
        // opened it, which is the exact bug the board already had once.
        var window = rows.TakeLast(CotMath.PercentileWindow)
            .Select(r => new CotPointDto(r.Period, r.Actual!.Value))
            .ToList();

        var nets = window.Select(p => p.Net).ToList();
        var latest = window[^1];
        var previous = window.Count > 1 ? window[^2].Net : (decimal?)null;
        var percentile = CotMath.Percentile(nets);

        return new CotDetailDto(
            code.ToUpperInvariant(),
            latest.Net,
            previous is { } p ? latest.Net - p : null,
            percentile,
            CotMath.Band(nets, previous),
            CotMath.IsExtreme(percentile),
            latest.Period,
            window.MaxBy(x => x.Net)!,
            window.MinBy(x => x.Net)!,
            window,
            CotWeekMath.Build(reports));
    }
}

public sealed class GetCotPositioningEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/cot", async (GetCotPositioningHandler handler, CancellationToken ct) =>
                Results.Ok(await handler.HandleAsync(ct)))
            .WithName("GetCotPositioning")
            .WithTags("Positioning")
            .Produces<CotResponse>();

        app.MapGet("/api/v1/cot/{code}", async (
                string code, GetCotDetailHandler handler, CancellationToken ct) =>
            {
                var detail = await handler.HandleAsync(code, ct);
                return detail is null ? Results.NotFound() : Results.Ok(detail);
            })
            .WithName("GetCotDetail")
            .WithTags("Positioning")
            .Produces<CotDetailDto>();
    }
}
