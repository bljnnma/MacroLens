using Scorecard.Api.Domain;
using Scorecard.Api.Infrastructure.Database.Seed;
using Scorecard.Api.Scoring.Contributors;
using Xunit;

namespace Scorecard.Api.Tests.Scoring;

/// <summary>
/// Profile v7 brought back GDP on all eight currencies and introduced CLAIMS as
/// the first USD-scoped RELEASE factor. Both changes are easy to get subtly
/// wrong in ways the golden scores would absorb without complaint.
/// </summary>
public class ProfileV7Tests
{
    /// <summary>
    /// Every market's weights must total exactly 100.
    ///
    /// Not cosmetic: <c>maxAbs</c> is the sum of participating weights, so a
    /// profile totalling 97 or 103 still produces a 0-100 score and still looks
    /// perfectly normal — it just quietly rescales every contribution. The only
    /// place the error would surface is a comparison between two markets, which
    /// is exactly what the dashboard does.
    /// </summary>
    [Fact]
    public void Every_active_profile_weights_exactly_one_hundred()
    {
        foreach (var profile in SeedData.Profiles(DateTimeOffset.UtcNow))
        {
            var total = profile.Weights.Where(w => w.IsEnabled).Sum(w => w.Weight);
            Assert.Equal(100m, total);
        }
    }

    /// <summary>
    /// GDP has to reach every currency or it cannot form a differential — the
    /// exact defect that kept it retired from v2 to v6, when only USD had a
    /// source.
    /// </summary>
    [Fact]
    public void Gdp_has_a_source_for_all_eight_currencies()
    {
        var currencies = SeedData.AllReleaseSources()
            .Where(s => s.IndicatorCode == "GDP_QOQ")
            .Select(s => s.Currency)
            .ToHashSet(StringComparer.Ordinal);

        Assert.Equal(
            new[] { "AUD", "CAD", "CHF", "EUR", "GBP", "JPY", "NZD", "USD" }.ToHashSet(StringComparer.Ordinal),
            currencies);
    }

    /// <summary>
    /// CLAIMS must stay UsdScoped. As a currency-scoped factor it would demand a
    /// reading for both legs of every pair, find one only for USD, and return
    /// null — the factor would silently never score, and the only symptom would
    /// be a coverage figure a few points light.
    /// </summary>
    [Fact]
    public void Claims_is_scoped_to_the_dollar()
    {
        var claims = SeedData.Factors().Single(f => f.Code == FactorCodes.Claims);

        Assert.Equal(FactorScope.UsdScoped, claims.Scope);
        Assert.Equal(FactorCategory.Labour, claims.Category);
    }

    /// <summary>
    /// Falling claims are a tightening labour market and therefore dollar
    /// strength. The sign has to arrive through TWO independent inversions —
    /// the indicator's CurrencyDirection (-1) and the asset's own dollar
    /// exposure — so it is asserted on assets that sit on opposite sides of the
    /// dollar rather than on one.
    /// </summary>
    [Fact]
    public void Falling_claims_read_as_dollar_strength_on_both_sides_of_a_pair()
    {
        decimal Claims(string symbol) =>
            Fixture.Score(symbol).Factors.Single(f => f.FactorCode == FactorCodes.Claims).Contribution;

        // Dollar-long instruments gain.
        Assert.True(Claims("DXY") > 0, $"DXY claims contribution was {Claims("DXY")}");
        Assert.True(Claims("USDJPY") > 0, $"USDJPY claims contribution was {Claims("USDJPY")}");

        // Dollar-short instruments lose, including gold, which is priced in
        // dollars and carries a -1 exposure like any USD-quoted pair.
        Assert.True(Claims("EURUSD") < 0, $"EURUSD claims contribution was {Claims("EURUSD")}");
        Assert.True(Claims("XAUUSD") < 0, $"XAUUSD claims contribution was {Claims("XAUUSD")}");
    }

    /// <summary>
    /// A USD-scoped factor reports ONE reading, not a differential. Two would
    /// mean the currency path ran and halved the score.
    /// </summary>
    [Fact]
    public void Claims_reports_a_single_dollar_reading()
    {
        var claims = Fixture.Score("EURUSD").Factors.Single(f => f.FactorCode == FactorCodes.Claims);

        var reading = Assert.Single(claims.Readings);
        Assert.Equal("USD", reading.Currency);

        // -1: EURUSD quotes in dollars, and that exposure is what turns a
        // dollar-positive reading into a negative contribution on this pair.
        Assert.Equal(-1, reading.Direction);
    }

    /// <summary>
    /// The level component needs 12 readings and GDP is quarterly, which was the
    /// second reason it stayed retired. The load window is 1825 days — twenty
    /// quarters — so it clears. Asserted rather than reasoned about, because the
    /// claim was true once and quietly stopped being true.
    /// </summary>
    [Fact]
    public void Quarterly_gdp_still_reaches_the_level_component()
    {
        var gdp = Fixture.Score("EURUSD").Factors.Single(f => f.FactorCode == FactorCodes.Gdp);

        Assert.NotNull(gdp.Normalized);
        Assert.DoesNotContain("direction only", gdp.ExplanationEn, StringComparison.OrdinalIgnoreCase);
    }
}
