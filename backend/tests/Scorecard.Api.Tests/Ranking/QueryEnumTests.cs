using Scorecard.Api.Domain;
using Scorecard.Api.Features.TopSetups;
using Scorecard.Api.Shared;
using Xunit;

namespace Scorecard.Api.Tests.Ranking;

public class QueryEnumTests
{
    /// <summary>
    /// The defect this helper exists for: responses call the market "forex" and
    /// "dollarIndex", but the default minimal-API binding only accepted "Forex".
    /// A client that echoed a value the API gave it got a 400.
    /// </summary>
    [Theory]
    [InlineData("forex", Market.Forex)]
    [InlineData("Forex", Market.Forex)]
    [InlineData("dollarIndex", Market.DollarIndex)]
    [InlineData("DOLLARINDEX", Market.DollarIndex)]
    public void Accepts_the_casing_the_api_emits(string value, Market expected)
    {
        Assert.True(QueryEnum.TryParse<Market>(value, out var parsed));
        Assert.Equal(expected, parsed);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Absent_means_no_filter_rather_than_an_error(string? value)
    {
        Assert.True(QueryEnum.TryParse<Market>(value, out var parsed));
        Assert.Null(parsed);
    }

    /// <summary>
    /// Enum.TryParse accepts any number for any enum. Without the IsDefined
    /// guard "99" would bind and reach a switch that has no arm for it.
    /// </summary>
    [Theory]
    [InlineData("banana")]
    [InlineData("99")]
    [InlineData("-1")]
    public void Rejects_values_no_switch_arm_covers(string value)
    {
        Assert.False(QueryEnum.TryParse<Market>(value, out var parsed));
        Assert.Null(parsed);
    }

    [Fact]
    public void Sort_parses_the_value_the_dashboard_sends()
    {
        Assert.True(QueryEnum.TryParse<SetupSort>("conviction", out var parsed));
        Assert.Equal(SetupSort.Conviction, parsed);
    }
}
