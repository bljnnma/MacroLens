using Scorecard.Api.Features.Positioning;
using Xunit;

namespace Scorecard.Api.Tests.Ranking;

public class CotMathTests
{
    private static List<decimal> Window(int count, decimal latest)
    {
        // count-1 evenly spread historical values from 1..count-1, then the latest.
        var window = Enumerable.Range(1, count - 1).Select(i => (decimal)i).ToList();
        window.Add(latest);
        return window;
    }

    [Fact]
    public void Percentile_ranks_the_latest_against_its_own_window()
    {
        Assert.Equal(99m, CotMath.Percentile(Window(100, 1000m)));
        Assert.Equal(0m, CotMath.Percentile(Window(100, -1000m)));
    }

    /// <summary>
    /// The same honesty gate the scoring engine applies: below a year of weekly
    /// reports the band is null, never a number computed on a handful of points.
    /// </summary>
    [Fact]
    public void Band_is_null_below_a_year_of_reports()
    {
        Assert.Null(CotMath.Band(Window(CotMath.MinimumWindow - 1, 10m), null));
        Assert.NotNull(CotMath.Band(Window(CotMath.MinimumWindow, 10m), null));
    }

    /// <summary>
    /// The badge IS LevelTrendNormalizer's output — the board's number and the
    /// heatmap breakdown's per-side reading come from one function. The first
    /// version banded a raw percentile instead, and gold showed −1 on the board
    /// while scoring +1 in the heatmap from the very same rows.
    /// </summary>
    [Theory]
    [InlineData(1000, 99, 2)]   // top of range and rising: level +1, direction +1
    [InlineData(-1000, -99, -2)] // bottom and falling: level -1, direction -1
    [InlineData(1000, 1001, 0)]  // top of range but FALLING: +1 level, -1 direction
    public void Band_is_the_engines_level_plus_direction(decimal latest, decimal previous, short expected)
    {
        Assert.Equal(expected, CotMath.Band(Window(100, latest), previous));
    }

    /// <summary>
    /// The window must equal the scoring loader's five-year reach (1825 days of
    /// weekly reports). A shorter board window recomputes the percentile on
    /// different data and contradicts the explanation text the engine writes.
    /// </summary>
    [Fact]
    public void Window_matches_the_scoring_loaders_history()
    {
        Assert.Equal(261, CotMath.PercentileWindow);
    }

    [Theory]
    [InlineData(95, true)]
    [InlineData(90, true)]
    [InlineData(89, false)]
    [InlineData(11, false)]
    [InlineData(10, true)]
    public void Extreme_flags_the_crowded_tails(decimal percentile, bool expected)
    {
        Assert.Equal(expected, CotMath.IsExtreme(percentile));
    }
}
