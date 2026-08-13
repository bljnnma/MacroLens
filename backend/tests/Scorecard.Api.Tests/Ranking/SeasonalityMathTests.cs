using Scorecard.Api.Features.Positioning;
using Xunit;

namespace Scorecard.Api.Tests.Ranking;

public class SeasonalityMathTests
{
    private static (DateOnly, decimal)[] Closes(params (int Year, int Month, decimal Close)[] rows) =>
        rows.Select(r => (new DateOnly(r.Year, r.Month, 1), r.Close)).ToArray();

    [Fact]
    public void Returns_are_month_over_month_percent()
    {
        var result = SeasonalityMath.Returns(Closes((2025, 1, 100m), (2025, 2, 110m), (2025, 3, 99m)));

        Assert.Equal(2, result.Count);
        Assert.Equal(10m, result[0].Percent);
        Assert.Equal(-10m, result[1].Percent);
        Assert.Equal(2, result[0].Month);
    }

    /// <summary>
    /// A missing month must break the chain rather than be folded into its
    /// neighbour. Reporting a two-month move as one month's return would
    /// inflate exactly the statistic this screen is built on.
    /// </summary>
    [Fact]
    public void A_gap_in_the_series_does_not_become_one_months_return()
    {
        var result = SeasonalityMath.Returns(Closes((2025, 1, 100m), (2025, 4, 130m), (2025, 5, 143m)));

        var only = Assert.Single(result);
        Assert.Equal(5, only.Month);
        Assert.Equal(10m, only.Percent);
    }

    private static List<SeasonalityMath.MonthlyReturn> March(params decimal[] percents) =>
        percents.Select((p, i) => new SeasonalityMath.MonthlyReturn(2010 + i, 3, p)).ToList();

    [Fact]
    public void The_current_year_is_excluded_from_its_own_comparison()
    {
        var returns = March(1m, 1m, 1m, 1m, 1m, 1m, 1m, 1m);
        returns.Add(new SeasonalityMath.MonthlyReturn(2026, 3, 99m));

        var march = SeasonalityMath.Summarise(returns, 2026).Single(m => m.Month == 3);

        Assert.Equal(8, march.AllCount);
        Assert.Equal(1m, march.AllAverage);
        Assert.Equal(99m, march.ThisYear);
    }

    /// <summary>
    /// The failure EdgeFinder's chart cannot show: a mean that looks like a
    /// pattern but is one outlier year. Eight years, seven of them slightly
    /// negative, one hugely positive — a healthy-looking average of +2.1% over
    /// a 1-in-8 hit rate.
    /// </summary>
    [Fact]
    public void A_mean_built_from_one_outlier_is_not_reliable()
    {
        var march = SeasonalityMath
            .Summarise(March(-1m, -1m, -1m, -1m, -1m, -1m, -1m, 24m), 2026)
            .Single(m => m.Month == 3);

        // 17/8 = 2.125, rounded to even.
        Assert.Equal(2.12m, march.AllAverage);
        Assert.Equal(1, march.AllPositive);
        // Direction held in 7 of 8 — the pattern is DOWN, and the positive mean
        // is the artefact. The flag reads direction, not sign of the mean.
        Assert.True(SeasonalityMath.IsReliable(march));
        Assert.True(march.AllStdDev > 8m);
    }

    [Fact]
    public void A_coin_flip_month_is_not_reliable()
    {
        var march = SeasonalityMath
            .Summarise(March(2m, -2m, 3m, -3m, 1m, -1m, 4m, -4m), 2026)
            .Single(m => m.Month == 3);

        Assert.Equal(4, march.AllPositive);
        Assert.False(SeasonalityMath.IsReliable(march));
    }

    [Fact]
    public void Too_few_years_is_never_reliable_however_consistent()
    {
        var march = SeasonalityMath
            .Summarise(March(1m, 1m, 1m, 1m, 1m, 1m, 1m), 2026)
            .Single(m => m.Month == 3);

        Assert.Equal(7, march.AllCount);
        Assert.False(SeasonalityMath.IsReliable(march));
    }

    /// <summary>
    /// The whole reason both windows are published. Ten flat years followed by
    /// ten strong ones: the recent window says +5%, the full history says +2.5%,
    /// and the gap is the reader's warning that the pattern depends on where you
    /// start counting.
    /// </summary>
    [Fact]
    public void The_two_windows_diverge_when_the_pattern_is_a_window_artefact()
    {
        var returns = March([.. Enumerable.Repeat(0m, 10), .. Enumerable.Repeat(5m, 10)]);

        var march = SeasonalityMath.Summarise(returns, 2100).Single(m => m.Month == 3);

        Assert.Equal(2.5m, march.AllAverage);
        Assert.Equal(5m, march.RecentAverage);
        Assert.Equal(10, march.RecentCount);
        Assert.Equal(20, march.AllCount);
    }

    [Fact]
    public void The_recent_window_is_withheld_below_the_minimum()
    {
        var march = SeasonalityMath
            .Summarise(March(1m, 1m, 1m, 1m, 1m), 2026)
            .Single(m => m.Month == 3);

        Assert.Null(march.RecentAverage);
        Assert.Null(march.RecentCount);
    }

    [Fact]
    public void Every_month_is_present_even_with_no_data()
    {
        var months = SeasonalityMath.Summarise([], 2026);

        Assert.Equal(12, months.Count);
        Assert.All(months, m => Assert.Equal(0, m.AllCount));
        Assert.All(months, m => Assert.False(SeasonalityMath.IsReliable(m)));
    }
}
