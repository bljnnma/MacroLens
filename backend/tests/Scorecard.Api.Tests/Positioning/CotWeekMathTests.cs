using Scorecard.Api.Domain;
using Scorecard.Api.Features.Positioning;
using Xunit;

namespace Scorecard.Api.Tests.Positioning;

public class CotWeekMathTests
{
    private static CotReport Report(int year, int month, int day, int longs, int shorts) =>
        new()
        {
            Code = "NASDAQ",
            ReportDate = new DateOnly(year, month, day),
            NoncommercialLong = longs,
            NoncommercialShort = shorts
        };

    /// <summary>
    /// Four consecutive NASDAQ reports from April 2025, transcribed from a
    /// published COT table. Every column here is one a reader can check against
    /// that table, which is the point: the arithmetic is conventional, and the
    /// convention is what makes this screen comparable to the tools traders
    /// already read.
    /// </summary>
    private static readonly CotReport[] April =
    [
        Report(2025, 4, 4, 70_420, 55_242),
        Report(2025, 4, 11, 73_557, 49_293),
        Report(2025, 4, 18, 72_564, 40_770),
        Report(2025, 4, 25, 76_663, 38_983)
    ];

    [Fact]
    public void Long_share_is_longs_over_non_commercial_open_interest()
    {
        var weeks = CotWeekMath.Build(April);

        Assert.Equal(56.04m, weeks[0].LongShare);
        Assert.Equal(59.88m, weeks[1].LongShare);
        Assert.Equal(64.03m, weeks[2].LongShare);
        Assert.Equal(66.29m, weeks[3].LongShare);
    }

    /// <summary>
    /// Shares are of the two speculative legs only, so they sum to 100 by
    /// construction. Commercials and small traders are not in the denominator —
    /// the same convention every COT chart uses.
    /// </summary>
    [Fact]
    public void Long_and_short_shares_sum_to_one_hundred()
    {
        foreach (var week in CotWeekMath.Build(April))
            Assert.Equal(100m, week.LongShare!.Value + week.ShortShare!.Value);
    }

    [Fact]
    public void Weekly_deltas_are_against_the_previous_report()
    {
        var weeks = CotWeekMath.Build(April);

        Assert.Equal(4_099, weeks[3].LongChange);
        Assert.Equal(-1_787, weeks[3].ShortChange);
        Assert.Equal(-8_523, weeks[2].ShortChange);
    }

    /// <summary>
    /// The share move is in PERCENTAGE POINTS and is exactly the difference of
    /// the two shares as displayed — a reader subtracting the column above from
    /// the column below must get this number, or the table argues with itself.
    /// </summary>
    [Fact]
    public void Share_change_is_the_difference_of_the_displayed_shares()
    {
        var weeks = CotWeekMath.Build(April);

        Assert.Equal(3.84m, weeks[1].LongShareChange);
        Assert.Equal(4.15m, weeks[2].LongShareChange);
        Assert.Equal(2.26m, weeks[3].LongShareChange);

        for (var i = 1; i < weeks.Count; i++)
            Assert.Equal(
                weeks[i].LongShare!.Value - weeks[i - 1].LongShare!.Value,
                weeks[i].LongShareChange);
    }

    /// <summary>
    /// The first row has nothing behind it. Nulls, not zeros: a fabricated
    /// "unchanged" is a market statement the data never made — the same rule
    /// the release parser follows when it drops a malformed row.
    /// </summary>
    [Fact]
    public void The_oldest_week_has_no_deltas()
    {
        var first = CotWeekMath.Build(April)[0];

        Assert.Null(first.LongChange);
        Assert.Null(first.ShortChange);
        Assert.Null(first.LongShareChange);
    }

    [Fact]
    public void Net_is_the_gap_between_the_legs_in_contracts()
    {
        var weeks = CotWeekMath.Build(April);

        Assert.Equal(37_680, weeks[3].Net);
        Assert.Equal(15_178, weeks[0].Net);
    }

    /// <summary>
    /// Net in contracts here, thousands on the header card. The two must agree
    /// once scaled, because they come from the same report and a reader will
    /// compare them.
    /// </summary>
    [Fact]
    public void Contract_net_scales_to_the_headline_net_in_thousands()
    {
        var week = CotWeekMath.Build(April)[^1];

        Assert.Equal(37.68m, week.Net / 1000m);
    }

    /// <summary>
    /// An empty market is not a balanced one. Returning 50 would draw a point
    /// sitting exactly on the neutral line, which reads as a real, deliberate
    /// balance rather than an absence of positions.
    /// </summary>
    [Fact]
    public void A_week_with_no_open_positions_reports_no_share_rather_than_fifty()
    {
        var week = Assert.Single(CotWeekMath.Build([Report(2025, 4, 4, 0, 0)]));

        Assert.Null(week.LongShare);
        Assert.Null(week.ShortShare);
        Assert.Equal(0, week.Net);
    }

    [Fact]
    public void An_empty_history_produces_an_empty_table()
    {
        Assert.Empty(CotWeekMath.Build([]));
    }
}
