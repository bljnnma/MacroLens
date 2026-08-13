using Scorecard.Api.Features.Positioning;
using Xunit;

namespace Scorecard.Api.Tests.Ranking;

public class TrendMathTests
{
    private static List<(DateOnly, decimal)> Closes(params decimal[] values) =>
        values.Select((v, i) => (new DateOnly(2026, 1, 1).AddDays(i), v)).ToList();

    [Fact]
    public void Averages_are_null_until_their_window_fills()
    {
        var points = TrendMath.WithAverages(Closes(1m, 2m, 3m, 4m));

        Assert.Null(points[0].Sma3);
        Assert.Null(points[1].Sma3);
        Assert.Equal(2m, points[2].Sma3);   // (1+2+3)/3
        Assert.Equal(3m, points[3].Sma3);   // (2+3+4)/3
        Assert.All(points, p => Assert.Null(p.Sma14));
    }

    /// <summary>
    /// The chart's newest SMA values must be the ones the normalizer scored
    /// from — same closes, same windows. If this drifts, the detail page shows
    /// a crossover the heatmap never saw.
    /// </summary>
    [Fact]
    public void Newest_averages_match_the_normalizers_windows()
    {
        var raw = Enumerable.Range(1, 20).Select(i => (decimal)(100 + i)).ToArray();
        var points = TrendMath.WithAverages(Closes(raw));
        var last = points[^1];

        Assert.Equal(raw.TakeLast(3).Average(), last.Sma3);
        Assert.Equal(raw.TakeLast(14).Average(), last.Sma14);
    }
}
