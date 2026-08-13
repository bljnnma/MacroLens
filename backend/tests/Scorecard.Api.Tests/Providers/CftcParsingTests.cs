using Scorecard.Api.Infrastructure.Providers;
using Xunit;

namespace Scorecard.Api.Tests.Providers;

public class CftcParsingTests
{
    private static CftcClient.CftcRow Row(string? date, string? longs, string? shorts) =>
        new(date, longs, shorts);

    /// <summary>The full path the sync takes: raw rows → legs → net observations.</summary>
    private static IReadOnlyList<ProviderObservation> Net(params CftcClient.CftcRow[] rows) =>
        CftcClient.ToObservations(CftcClient.ToReadings(rows));

    /// <summary>
    /// The live EUR figures from the 2026-08-04 report, verified during the
    /// provider probe: 201,847 long vs 259,938 short is a net SHORT of
    /// -58.091 thousand contracts. The sign is the entire point of the factor.
    /// </summary>
    [Fact]
    public void Net_is_longs_minus_shorts_in_thousands()
    {
        var result = Net(
            [Row("2026-08-04T00:00:00.000", "201847", "259938")]);

        var observation = Assert.Single(result);
        Assert.Equal(new DateOnly(2026, 8, 4), observation.Date);
        Assert.Equal(-58.091m, observation.Value);
    }

    [Fact]
    public void Socrata_timestamp_reduces_to_its_date_part()
    {
        var result = Net(
            [Row("2026-08-04T00:00:00.000", "10", "5"), Row("2026-08-04", "10", "5")]);

        Assert.Equal(2, result.Count);
        Assert.All(result, o => Assert.Equal(new DateOnly(2026, 8, 4), o.Date));
    }

    /// <summary>
    /// A malformed row is dropped, never zeroed: a fabricated 0 would read as
    /// "specs are flat", which is a real market statement the data never made.
    /// </summary>
    [Theory]
    [InlineData(null, "10", "5")]
    [InlineData("not-a-date", "10", "5")]
    [InlineData("2026-08-04", null, "5")]
    [InlineData("2026-08-04", "10", "abc")]
    public void Malformed_rows_are_dropped(string? date, string? longs, string? shorts)
    {
        Assert.Empty(Net(Row(date, longs, shorts)));
    }

    /// <summary>
    /// The legs survive the trip, because the chart draws them directly. The
    /// net is a lossy summary of this pair, not the other way round.
    /// </summary>
    [Fact]
    public void Legs_are_kept_as_whole_contracts()
    {
        var reading = Assert.Single(
            CftcClient.ToReadings([Row("2026-04-25T00:00:00.000", "76663", "38983")]));

        Assert.Equal(76663, reading.Long);
        Assert.Equal(38983, reading.Short);
    }

    /// <summary>
    /// Socrata sometimes serialises a whole-number column with a decimal point.
    /// int.TryParse rejects "76663.0" outright, which would drop the week
    /// silently — and a dropped week is invisible in a chart of 261 bars.
    /// </summary>
    [Fact]
    public void Contract_counts_written_with_a_decimal_point_still_parse()
    {
        var reading = Assert.Single(
            CftcClient.ToReadings([Row("2026-04-25", "76663.0", "38983.00")]));

        Assert.Equal(76663, reading.Long);
        Assert.Equal(38983, reading.Short);
    }

    [Fact]
    public void A_dead_contract_name_would_surface_as_stale_not_wrong()
    {
        // Not a parser behaviour — a seed contract. The client matches the
        // market name EXACTLY because the CFTC leaves renamed contracts' old
        // names serving frozen data ("U.S. DOLLAR INDEX - ICE FUTURES U.S."
        // stopped 2022-02-01). If a seeded name ever dies the same way, rows
        // keep parsing fine and freshness is the only tell — which is what
        // MaxAgeDays (30) and the scheduler's overdue flag exist to catch.
        // This test pins the assumption the seeds rely on.
        var frozen = Net(
            [Row("2022-02-01T00:00:00.000", "43897", "9326")]);

        var observation = Assert.Single(frozen);
        Assert.Equal(new DateOnly(2022, 2, 1), observation.Date);
    }
}
