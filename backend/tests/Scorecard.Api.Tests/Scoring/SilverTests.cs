using Scorecard.Api.Domain;
using Scorecard.Api.Infrastructure.Database.Seed;
using Scorecard.Api.Scoring.Contributors;
using Xunit;

namespace Scorecard.Api.Tests.Scoring;

/// <summary>
/// Silver was added without a single profile change, which is the claim worth
/// pinning: a new asset in an existing market should inherit that market's
/// profile whole. If it ever needs bespoke handling, these break first.
/// </summary>
public class SilverTests
{
    [Fact]
    public void Silver_scores_on_the_metals_profile_with_full_coverage()
    {
        var result = Fixture.Score("XAGUSD");

        Assert.Equal(1m, result.Coverage);
        Assert.True(result.IsSufficient);
    }

    /// <summary>
    /// Every weighted Metals factor has to produce a reading, or the asset is
    /// only pretending to be scored. Asserted against the PROFILE rather than a
    /// hardcoded list, so a future weight change cannot leave this passing while
    /// silver quietly loses a factor.
    /// </summary>
    [Fact]
    public void Silver_reads_every_factor_its_profile_weights()
    {
        var metals = SeedData.Profiles(DateTimeOffset.UtcNow)
            .Single(p => p.Market == Market.Metals);

        var scored = Fixture.Score("XAGUSD").Factors
            .Where(f => f.Normalized is not null)
            .Select(f => f.FactorCode)
            .ToHashSet(StringComparer.Ordinal);

        var missing = metals.Weights
            .Where(w => w.IsEnabled && !scored.Contains(w.FactorCode))
            .Select(w => w.FactorCode)
            .ToArray();

        Assert.Empty(missing);
    }

    /// <summary>
    /// Gold and silver share a profile, not a score. The fixture stages their
    /// trends pulling apart on purpose — if these ever matched it would mean the
    /// asset-level readings (COT and TREND) had collapsed onto one instrument.
    /// </summary>
    [Fact]
    public void Silver_and_gold_do_not_share_a_score()
    {
        Assert.NotEqual(Fixture.Score("XAUUSD").Score, Fixture.Score("XAGUSD").Score);
    }

    /// <summary>
    /// COT must come from silver's OWN contract. Routing it through the USD leg
    /// would double-count the dollar under a silver label — the same mistake the
    /// gold rename fixed in profile v4.
    /// </summary>
    [Fact]
    public void Silver_positioning_reads_its_own_comex_contract()
    {
        var cot = Fixture.Score("XAGUSD").Factors.Single(f => f.FactorCode == FactorCodes.Cot);

        var reading = Assert.Single(cot.Readings);
        Assert.Equal("XAGUSD", reading.Currency);
    }

    /// <summary>
    /// The silver contract is seeded by its EXACT CFTC name. A prefix match
    /// would also hit "SILVER" variants on other exchanges, and the CFTC leaves
    /// renamed contracts serving frozen rows — the trap that already caught the
    /// dollar index and the Nasdaq mini.
    /// </summary>
    [Fact]
    public void Silver_is_wired_to_the_probed_sources()
    {
        var sources = SeedData.AllReleaseSources()
            .Where(s => s.Currency == "XAGUSD")
            .ToDictionary(s => s.IndicatorCode, s => s.ProviderSeriesId, StringComparer.Ordinal);

        Assert.Equal("SILVER - COMMODITY EXCHANGE INC.", sources["COT_NET"]);
        Assert.Equal("SLV", sources["TREND"]);
        Assert.Equal("monthly:SLV", sources["MONTHLY_CLOSE"]);
    }
}
