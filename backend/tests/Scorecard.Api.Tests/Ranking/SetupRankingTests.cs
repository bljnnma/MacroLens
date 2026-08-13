using Scorecard.Api.Domain;
using Scorecard.Api.Features.TopSetups;
using Xunit;

namespace Scorecard.Api.Tests.Ranking;

/// <summary>
/// Ordering is a pure function over stored scores, so the ranking contract is
/// testable without a database — the same property that makes the scoring
/// contributors and the sync cadence policy testable.
/// </summary>
public class SetupRankingTests
{
    private static AssetScore S(string symbol, decimal score) => new()
    {
        AssetId = Guid.NewGuid(),
        Asset = new Asset { Symbol = symbol },
        Score = score
    };

    /// <summary>The live board on 2026-08-08, which is where the bug surfaced.</summary>
    private static AssetScore[] Board() =>
    [
        S("USDCHF", 65.9m), S("DXY", 61.3m), S("EURUSD", 55.3m), S("NZDUSD", 54.3m),
        S("USDCAD", 53.7m), S("USDJPY", 49.0m), S("AUDUSD", 45.7m), S("GBPUSD", 45.3m),
        S("XAUUSD", 42.5m), S("NASDAQ", 36.8m)
    ];

    private static string[] Order(SetupSort sort, int take) =>
        SetupRanking.Apply(Board(), sort).Take(take).Select(s => s.Asset!.Symbol).ToArray();

    [Fact]
    public void Score_sort_is_the_league_table()
    {
        Assert.Equal(
            ["USDCHF", "DXY", "EURUSD", "NZDUSD", "USDCAD"],
            Order(SetupSort.Score, 5));
    }

    /// <summary>
    /// The defect this sort exists to fix. Truncating a score-ordered list at 8
    /// of 10 kept USDJPY — one point off neutral, the weakest reading on the
    /// board — and dropped NASDAQ, which was 13.2 points from neutral and the
    /// second-strongest. It also dropped the only metal, which left the
    /// dashboard's Metals tab rendering an empty state.
    /// </summary>
    [Fact]
    public void Conviction_sort_keeps_the_strongest_bearish_readings_inside_the_limit()
    {
        var top8 = Order(SetupSort.Conviction, 8);

        Assert.Equal("NASDAQ", top8[1]);
        Assert.Contains("XAUUSD", top8);
        Assert.DoesNotContain("USDJPY", top8);
    }

    [Fact]
    public void Conviction_sort_orders_by_distance_from_the_neutral_line()
    {
        Assert.Equal(
            ["USDCHF", "NASDAQ", "DXY", "XAUUSD", "EURUSD"],
            Order(SetupSort.Conviction, 5));
    }

    /// <summary>
    /// NZDUSD (+4.3) and AUDUSD (-4.3) are equidistant from 50. Without an
    /// explicit tiebreak their order would follow whatever sequence the database
    /// returned, so the same board could rank differently between requests.
    /// </summary>
    [Fact]
    public void Equal_conviction_breaks_bullish_first()
    {
        var order = Order(SetupSort.Conviction, 8);
        Assert.True(
            Array.IndexOf(order, "NZDUSD") < Array.IndexOf(order, "AUDUSD"));
    }

    [Fact]
    public void Both_sorts_are_stable_against_input_order()
    {
        foreach (var sort in new[] { SetupSort.Score, SetupSort.Conviction })
        {
            var forward = SetupRanking.Apply(Board(), sort)
                .Select(s => s.Asset!.Symbol).ToArray();
            var reversed = SetupRanking.Apply(Board().Reverse(), sort)
                .Select(s => s.Asset!.Symbol).ToArray();

            Assert.Equal(forward, reversed);
        }
    }
}
