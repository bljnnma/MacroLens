using Scorecard.Api.Infrastructure.Database.Seed;
using Scorecard.Api.Scoring;
using Scorecard.Api.Scoring.Contributors;
using Xunit;

namespace Scorecard.Api.Tests.Scoring;

/// <summary>
/// The seasonality screen exists because the data is interesting; it is not
/// scored because acting on it would be a forecast. That separation is a
/// product promise, and a promise enforced only by intention is one profile
/// edit away from being broken.
/// </summary>
public class SeasonalityIsNeverScoredTests
{
    [Fact]
    public void No_profile_weights_the_seasonality_factor()
    {
        var offending = SeedData.Profiles(DateTimeOffset.UtcNow)
            .Where(p => p.Weights.Any(w => w.FactorCode == FactorCodes.Season))
            .Select(p => p.Market.ToString())
            .ToArray();

        Assert.Empty(offending);
    }

    /// <summary>
    /// And no contributor implements it either, so even a stray weight row
    /// could not produce a reading.
    /// </summary>
    [Fact]
    public void No_contributor_produces_a_seasonality_reading()
    {
        var offending = typeof(FactorContributorBase).Assembly.GetTypes()
            .Where(t => t is { IsAbstract: false, IsInterface: false })
            .Where(t => typeof(IScoreContributor).IsAssignableFrom(t))
            .Select(Activator.CreateInstance)
            .Cast<IScoreContributor>()
            .Where(c => c is FactorContributorBase { FactorCode: FactorCodes.Season })
            .ToArray();

        Assert.Empty(offending);
    }
}
