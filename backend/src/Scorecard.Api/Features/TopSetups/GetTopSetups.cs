using Scorecard.Api.Domain;
using Scorecard.Api.Infrastructure.Database.ReadModel;
using Scorecard.Api.Infrastructure.Localization;
using Scorecard.Api.Scoring;
using Scorecard.Api.Shared;

namespace Scorecard.Api.Features.TopSetups;

/// <summary>
/// How the ranking is ordered before <c>limit</c> truncates it.
/// </summary>
public enum SetupSort
{
    /// <summary>Highest score first. The Markets ordering — a league table.</summary>
    Score = 0,

    /// <summary>
    /// Furthest from the neutral line first, in either direction.
    ///
    /// A score of 37 is not a weak setup, it is a strong bearish one. Ordering by
    /// score alone stacks the whole short side at the bottom, where a limit cuts
    /// it away: at limit 8 of 10 assets this hid the second-strongest reading in
    /// the universe while keeping the most neutral one.
    /// </summary>
    Conviction = 1
}

/// <summary>
/// Ordering only, no I/O — the ranking rule is the part worth pinning down in a
/// test, so it does not live inside a handler that needs a database.
/// </summary>
public static class SetupRanking
{
    public static IOrderedEnumerable<AssetScore> Apply(
        IEnumerable<AssetScore> scores, SetupSort sort) => sort switch
    {
        SetupSort.Conviction => scores
            .OrderByDescending(s => Math.Abs(s.Score - EngineVersion.BaseScore))
            // Ties break bullish-first, then by symbol, so equal conviction does
            // not leave the order at the mercy of the row order the database
            // happened to return.
            .ThenByDescending(s => s.Score)
            .ThenBy(s => s.Asset!.Symbol, StringComparer.Ordinal),
        _ => scores
            .OrderByDescending(s => s.Score)
            .ThenBy(s => s.Asset!.Symbol, StringComparer.Ordinal)
    };
}

public sealed record TopSetupItem(
    int Rank,
    string Symbol,
    string Name,
    Market Market,
    decimal Score,
    Bias Bias,
    decimal Coverage,
    bool IsSufficient,
    /// <summary>True only when every weighted factor came from a provider.</summary>
    bool IsFullyReal,
    /// <summary>
    /// Share of the profile's weight backed by provider data, 0–1. Reported
    /// alongside the flag because after C3b most pairs sit between the two
    /// extremes — "hybrid" alone would hide the difference between an asset
    /// that is 48% real and one that is 5% real.
    /// </summary>
    decimal RealShare,
    DateTimeOffset DataAsOf);

public sealed class GetTopSetupsHandler(
    LatestScoresQuery query,
    ProvenanceQuery provenance,
    ILocaleContext locale)
{
    public async Task<IReadOnlyList<TopSetupItem>> HandleAsync(
        Market? market, int limit, SetupSort sort, CancellationToken ct)
    {
        var scores = await query.LatestAsync(ct);
        var byAsset = await provenance.EvaluateAsync(scores.Select(s => s.Asset!), ct);

        var eligible = scores
            // Insufficient coverage is excluded from the RANKING but the score
            // still exists and stays visible on the asset's own page.
            .Where(s => s.IsSufficient)
            .Where(s => market is null || s.Asset!.Market == market);

        // Ordered here rather than in LatestScoresQuery: that query feeds Markets
        // and the heatmap too, and both want the league table.
        return SetupRanking.Apply(eligible, sort)
            .Take(limit)
            .Select((s, i) =>
            {
                var p = byAsset.GetValueOrDefault(s.AssetId, AssetProvenance.None);
                return new TopSetupItem(
                    i + 1,
                    s.Asset!.Symbol,
                    s.Asset.Name.For(locale.Locale),
                    s.Asset.Market,
                    s.Score,
                    s.Bias,
                    s.Coverage,
                    s.IsSufficient,
                    p.IsFullyReal,
                    p.RealShare,
                    s.DataAsOf);
            })
            .ToList();
    }
}

public sealed class GetTopSetupsEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapGet("/api/v1/top-setups", async (
                GetTopSetupsHandler handler,
                string? market,
                int? limit,
                string? sort,
                CancellationToken ct) =>
        {
            if (!QueryEnum.TryParse<Market>(market, out var m))
                return QueryEnum.Rejected<Market>("market", market);
            if (!QueryEnum.TryParse<SetupSort>(sort, out var s))
                return QueryEnum.Rejected<SetupSort>("sort", sort);

            return Results.Ok(
                await handler.HandleAsync(m, limit ?? 8, s ?? SetupSort.Score, ct));
        })
            .WithName("GetTopSetups")
            .WithTags("Dashboard")
            // Declared explicitly: without it the OpenAPI document carries no
            // response schema, and the frontend's generated types would be empty.
            .Produces<IReadOnlyList<TopSetupItem>>();
}
