using Scorecard.Api.Domain;
using Scorecard.Api.Infrastructure.Database.Seed;
using Scorecard.Api.Scoring.Contributors;
using Xunit;

namespace Scorecard.Api.Tests.Scoring;

/// <summary>
/// The S&amp;P 500 joins Indices the way silver joined Metals: seed rows, no
/// profile change. Its COT contract is the part worth pinning — the CFTC has now
/// retired three of the names this project would once have guessed.
/// </summary>
public class SpxTests
{
    [Fact]
    public void Spx_scores_on_the_index_profile_with_full_coverage()
    {
        var result = Fixture.Score("SPX");

        Assert.Equal(1m, result.Coverage);
        Assert.True(result.IsSufficient);
    }

    [Fact]
    public void Spx_reads_every_factor_its_profile_weights()
    {
        var indices = SeedData.Profiles(DateTimeOffset.UtcNow)
            .Single(p => p.Market == Market.Indices);

        var scored = Fixture.Score("SPX").Factors
            .Where(f => f.Normalized is not null)
            .Select(f => f.FactorCode)
            .ToHashSet(StringComparer.Ordinal);

        var missing = indices.Weights
            .Where(w => w.IsEnabled && !scored.Contains(w.FactorCode))
            .Select(w => w.FactorCode)
            .ToArray();

        Assert.Empty(missing);
    }

    /// <summary>
    /// Two indices on one profile must still score independently — their COT and
    /// TREND readings come from their own instruments.
    /// </summary>
    [Fact]
    public void Spx_and_nasdaq_do_not_share_a_score()
    {
        Assert.NotEqual(Fixture.Score("NASDAQ").Score, Fixture.Score("SPX").Score);
    }

    [Fact]
    public void Spx_positioning_reads_its_own_contract()
    {
        var cot = Fixture.Score("SPX").Factors.Single(f => f.FactorCode == FactorCodes.Cot);

        var reading = Assert.Single(cot.Readings);
        Assert.Equal("SPX", reading.Currency);
    }

    /// <summary>
    /// "E-MINI S&amp;P 500 STOCK INDEX" is the name every older reference uses,
    /// and it froze on 2022-02-01 — still answering, still with four-year-old
    /// positioning. The seeded name has to be the consolidated series, which
    /// spans that rename and carries 607 weekly reports against the live
    /// e-mini's 237.
    /// </summary>
    [Fact]
    public void Spx_is_wired_to_the_live_contract_not_the_frozen_one()
    {
        var sources = SeedData.AllReleaseSources()
            .Where(s => s.Currency == "SPX")
            .ToDictionary(s => s.IndicatorCode, s => s.ProviderSeriesId, StringComparer.Ordinal);

        Assert.Equal("S&P 500 Consolidated - CHICAGO MERCANTILE EXCHANGE", sources["COT_NET"]);
        Assert.DoesNotContain("STOCK INDEX", sources["COT_NET"], StringComparison.Ordinal);

        // Both index assets read consolidated series. They sit side by side on
        // the board, and a percentile taken over 4.5 years does not mean the
        // same thing as one taken over 11.6.
        var nasdaq = SeedData.AllReleaseSources()
            .Single(s => s.Currency == "NASDAQ" && s.IndicatorCode == "COT_NET");

        Assert.Contains("Consolidated", nasdaq.ProviderSeriesId, StringComparison.Ordinal);

        Assert.Equal("SP500", sources["TREND"]);

        // NOT FRED's SP500. That series keeps a rolling ten years because S&P
        // restricts redistribution, and a seasonality screen built to expose
        // ten-year artefacts cannot be sourced from a ten-year window.
        Assert.Equal("monthly:SPY", sources["MONTHLY_CLOSE"]);
    }
}
