using Scorecard.Api.Domain;
using Scorecard.Api.Infrastructure.Providers;
using Xunit;

namespace Scorecard.Api.Tests.Providers;

public class SeriesTransformTests
{
    private static ProviderObservation O(int day, decimal value) =>
        new(new DateOnly(2026, 8, day), value);

    /// <summary>
    /// The bug this transform exists for, in its original numbers: FRED's
    /// IC4WSA published 199,000 people while the indicator's bands (8 and 25)
    /// and its label are written in thousands. Stored raw, the reading printed
    /// as "199000K" and sat three orders of magnitude away from the thresholds
    /// meant to classify it.
    /// </summary>
    [Fact]
    public void Thousands_rescales_a_headcount_onto_the_declared_unit()
    {
        var result = SeriesTransforms.Apply(
            SeriesTransform.Thousands,
            [O(1, 199_000m), O(8, 205_500m)]);

        Assert.Equal(199m, result[0].Value);
        Assert.Equal(205.5m, result[1].Value);
    }

    /// <summary>
    /// Every observation converts, not just the newest. The level component
    /// ranks the latest value against its own history, so a half-converted
    /// series would rank 199 against a window of 200,000-scale numbers and read
    /// as an all-time low every single week.
    /// </summary>
    [Fact]
    public void Thousands_converts_the_whole_history()
    {
        var result = SeriesTransforms.Apply(
            SeriesTransform.Thousands,
            [O(1, 210_000m), O(8, 205_000m), O(15, 199_000m)]);

        Assert.All(result, r => Assert.True(r.Value < 1000m, $"{r.Value} was left unconverted"));
    }

    /// <summary>Level is the identity — the contrast that makes the above a choice.</summary>
    [Fact]
    public void Level_leaves_the_published_number_alone()
    {
        var result = SeriesTransforms.Apply(SeriesTransform.Level, [O(1, 199_000m)]);

        Assert.Equal(199_000m, Assert.Single(result).Value);
    }

    [Fact]
    public void An_empty_series_transforms_to_nothing()
    {
        Assert.Empty(SeriesTransforms.Apply(SeriesTransform.Thousands, []));
    }
}
