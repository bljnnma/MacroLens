using Scorecard.Api.Scoring.Normalization;
using Xunit;

namespace Scorecard.Api.Tests.Scoring;

public class PriceTrendNormalizerTests
{
    private static List<decimal> Closes(params decimal[] values) => [.. values];

    /// <summary>Steadily rising: 3d above 14d, slope up → the full +2.</summary>
    [Fact]
    public void Aligned_uptrend_scores_plus_two()
    {
        var closes = Enumerable.Range(1, 20).Select(i => 100m + i).ToList();
        Assert.Equal((short)2, PriceTrendNormalizer.Evaluate(closes));
    }

    [Fact]
    public void Aligned_downtrend_scores_minus_two()
    {
        var closes = Enumerable.Range(1, 20).Select(i => 100m - i).ToList();
        Assert.Equal((short)-2, PriceTrendNormalizer.Evaluate(closes));
    }

    /// <summary>
    /// A bounce inside a decline: the last three closes jump above the 14-day
    /// average while that average still falls. The crossover says +2, the slope
    /// disagrees, and the disagreement must cost a step — +1, not +2. This
    /// moderation is the entire reason the slope term exists.
    /// </summary>
    [Fact]
    public void Countertrend_bounce_is_moderated_to_plus_one()
    {
        // A steep fall from 200 to 50, then a sharp 3-day bounce. The bounce
        // lifts the 3-day average above the depressed 14-day one (crossover +2),
        // but the 14-day slope — today's average against yesterday's, i.e. the
        // newest close against the one that just left the window — still points
        // down, because 115 replaced 150. Disagreement costs a step: +1.
        List<decimal> closes =
        [
            200m, 190m, 180m, 170m, 160m, 150m, 140m, 130m, 120m, 110m,
            100m, 90m, 80m, 70m, 60m, 55m, 50m, 105m, 110m, 115m
        ];

        Assert.Equal((short)1, PriceTrendNormalizer.Evaluate(closes));
    }

    [Fact]
    public void Fade_inside_a_rally_is_moderated_to_minus_one()
    {
        // Mirror image: a long climb, then a 3-day fade below the inflated
        // 14-day average while the slope still rises (105 replaced 70).
        List<decimal> closes =
        [
            20m, 30m, 40m, 50m, 60m, 70m, 80m, 90m, 100m, 110m,
            120m, 130m, 140m, 150m, 160m, 165m, 170m, 115m, 110m, 105m
        ];

        Assert.Equal((short)-1, PriceTrendNormalizer.Evaluate(closes));
    }

    /// <summary>
    /// Fourteen closes are not enough — the slope needs yesterday's 14-day
    /// average too. A truncated window would silently be a different indicator,
    /// so the answer is null, not a guess.
    /// </summary>
    [Fact]
    public void Below_fifteen_closes_is_null()
    {
        var closes = Enumerable.Range(1, PriceTrendNormalizer.LongWindow).Select(i => (decimal)i).ToList();
        Assert.Null(PriceTrendNormalizer.Evaluate(closes));
        closes.Add(15m);
        Assert.NotNull(PriceTrendNormalizer.Evaluate(closes));
    }

    /// <summary>Only the newest fifteen-ish closes matter; ancient history must not.</summary>
    [Fact]
    public void Old_history_does_not_leak_into_the_averages()
    {
        var quiet = Enumerable.Range(1, 20).Select(i => 100m + i).ToList();
        var noisy = Enumerable.Repeat(500m, 200).Concat(quiet).ToList();

        Assert.Equal(PriceTrendNormalizer.Evaluate(quiet), PriceTrendNormalizer.Evaluate(noisy));
    }
}
