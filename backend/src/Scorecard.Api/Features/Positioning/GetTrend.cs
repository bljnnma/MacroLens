using Microsoft.EntityFrameworkCore;
using Scorecard.Api.Infrastructure.Database;
using Scorecard.Api.Scoring.Contributors;
using Scorecard.Api.Scoring.Normalization;
using Scorecard.Api.Shared;

namespace Scorecard.Api.Features.Positioning;

/// <summary>One daily close with its rolling averages, both null until enough closes exist.</summary>
public sealed record TrendPointDto(DateOnly Date, decimal Close, decimal? Sma3, decimal? Sma14);

public sealed record TrendAssetDto(
    string Symbol,
    decimal Close,
    DateOnly AsOf,
    /// <summary>The same −2…+2 the heatmap cell shows — produced by the same normalizer.</summary>
    short? Score,
    decimal Sma3,
    decimal Sma14,
    /// <summary>
    /// Where the closes came from, e.g. "GLD · alphaVantage". Shown on every
    /// card, not only the proxied one: gold prints roughly a tenth of spot, and
    /// a reader who cannot see WHICH series produced the number would conclude
    /// the data is broken — the lesson the Fed-broad dollar index taught.
    /// </summary>
    string? Source,
    IReadOnlyList<TrendPointDto> History);

public sealed record TrendResponse(
    DateOnly? AsOf,
    IReadOnlyList<TrendAssetDto> Assets);

public sealed record TrendDetailDto(
    string Symbol,
    decimal Close,
    decimal? DailyChange,
    DateOnly AsOf,
    short? Score,
    decimal Sma3,
    decimal Sma14,
    string? Source,
    /// <summary>A year of closes with rolling SMAs, oldest first.</summary>
    IReadOnlyList<TrendPointDto> History);

/// <summary>
/// SMA series for the chart, computed HERE rather than in the browser: the
/// crossover the chart shows must be the crossover the score was computed from,
/// and two implementations of a rolling mean is one more than can stay equal.
/// </summary>
public static class TrendMath
{
    public static List<TrendPointDto> WithAverages(IReadOnlyList<(DateOnly Date, decimal Close)> closes)
    {
        var result = new List<TrendPointDto>(closes.Count);

        for (var i = 0; i < closes.Count; i++)
        {
            result.Add(new TrendPointDto(
                closes[i].Date,
                closes[i].Close,
                Rolling(closes, i, PriceTrendNormalizer.ShortWindow),
                Rolling(closes, i, PriceTrendNormalizer.LongWindow)));
        }

        return result;
    }

    private static decimal? Rolling(IReadOnlyList<(DateOnly Date, decimal Close)> closes, int index, int length)
    {
        if (index + 1 < length) return null;

        var sum = 0m;
        for (var i = index - length + 1; i <= index; i++) sum += closes[i].Close;
        return Math.Round(sum / length, 6);
    }
}

public sealed class GetTrendHandler(AppDbContext db)
{
    /// <summary>~3 months for the board sparkline; a year on the detail page.</summary>
    private const int BoardPoints = 60;
    private const int DetailPoints = 261;

    public async Task<TrendResponse> HandleAsync(CancellationToken ct)
    {
        var series = await LoadAsync(null, ct);
        var sources = await SourcesAsync(ct);

        var assets = series
            .Select(pair => Build(pair.Key, pair.Value, BoardPoints, sources.GetValueOrDefault(pair.Key)))
            .Where(a => a is not null)
            .Select(a => a!)
            // Strongest trend first, bullish above bearish on ties — the same
            // conviction idea the dashboard ranking uses.
            .OrderByDescending(a => Math.Abs(a.Score ?? 0))
            .ThenByDescending(a => a.Score ?? 0)
            .ThenBy(a => a.Symbol, StringComparer.Ordinal)
            .ToList();

        return new TrendResponse(
            assets.Count == 0 ? null : assets.Max(a => a.AsOf),
            assets);
    }

    public async Task<TrendDetailDto?> HandleDetailAsync(string symbol, CancellationToken ct)
    {
        var series = await LoadAsync(symbol.ToUpperInvariant(), ct);
        if (series.Count == 0) return null;

        var sources = await SourcesAsync(ct);
        var (code, closes) = series.First();
        var asset = Build(code, closes, DetailPoints, sources.GetValueOrDefault(code));
        if (asset is null) return null;

        var previous = closes.Count > 1 ? closes[^2].Close : (decimal?)null;

        return new TrendDetailDto(
            asset.Symbol,
            asset.Close,
            previous is { } p ? asset.Close - p : null,
            asset.AsOf,
            asset.Score,
            asset.Sma3,
            asset.Sma14,
            asset.Source,
            asset.History);
    }

    /// <summary>Provenance per symbol, straight from the mapping rows.</summary>
    private async Task<Dictionary<string, string>> SourcesAsync(CancellationToken ct)
    {
        var rows = await db.IndicatorSources
            .AsNoTracking()
            .Where(s => s.Indicator!.FactorCode == FactorCodes.Trend)
            .Select(s => new { s.CurrencyCode, s.Provider, s.ProviderSeriesId })
            .ToListAsync(ct);

        return rows.ToDictionary(
            r => r.CurrencyCode,
            r => $"{r.ProviderSeriesId} · {r.Provider}");
    }

    private async Task<Dictionary<string, List<(DateOnly Date, decimal Close)>>> LoadAsync(
        string? symbol, CancellationToken ct)
    {
        var query = db.IndicatorReleases
            .AsNoTracking()
            .Where(r => r.Indicator!.FactorCode == FactorCodes.Trend && r.Actual != null);

        if (symbol is not null) query = query.Where(r => r.CurrencyCode == symbol);

        var rows = await query
            .OrderBy(r => r.Period)
            .Select(r => new { r.CurrencyCode, r.Period, r.Actual })
            .ToListAsync(ct);

        return rows
            .GroupBy(r => r.CurrencyCode)
            .ToDictionary(g => g.Key, g => g.Select(r => (r.Period, r.Actual!.Value)).ToList());
    }

    private static TrendAssetDto? Build(
        string symbol, List<(DateOnly Date, decimal Close)> closes, int points, string? source)
    {
        if (closes.Count == 0) return null;

        var window = TrendMath.WithAverages(closes.TakeLast(DetailPoints).ToList());
        var latest = window[^1];
        if (latest.Sma3 is null || latest.Sma14 is null) return null;

        return new TrendAssetDto(
            symbol,
            latest.Close,
            latest.Date,
            PriceTrendNormalizer.Evaluate(closes.Select(c => c.Close).ToList()),
            latest.Sma3.Value,
            latest.Sma14.Value,
            source,
            window.TakeLast(points).ToList());
    }
}

public sealed class GetTrendEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/trend", async (GetTrendHandler handler, CancellationToken ct) =>
                Results.Ok(await handler.HandleAsync(ct)))
            .WithName("GetTrend")
            .WithTags("Positioning")
            .Produces<TrendResponse>();

        app.MapGet("/api/v1/trend/{symbol}", async (
                string symbol, GetTrendHandler handler, CancellationToken ct) =>
            {
                var detail = await handler.HandleDetailAsync(symbol, ct);
                return detail is null ? Results.NotFound() : Results.Ok(detail);
            })
            .WithName("GetTrendDetail")
            .WithTags("Positioning")
            .Produces<TrendDetailDto>();
    }
}
