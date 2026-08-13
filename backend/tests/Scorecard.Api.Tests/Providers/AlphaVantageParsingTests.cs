using Scorecard.Api.Infrastructure.Providers;
using Xunit;

namespace Scorecard.Api.Tests.Providers;

public class AlphaVantageParsingTests
{
    private const string Series = """
    {
      "Meta Data": { "2. Symbol": "GLD" },
      "Time Series (Daily)": {
        "2026-08-12": { "1. open": "402.0", "4. close": "404.9200", "5. volume": "1" },
        "2026-08-11": { "1. open": "403.0", "4. close": "400.9600", "5. volume": "1" },
        "2026-08-10": { "1. open": "401.0", "4. close": "402.5400", "5. volume": "1" }
      }
    }
    """;

    [Fact]
    public void Closes_are_parsed_oldest_first()
    {
        var result = AlphaVantageClient.Parse(Series, new DateOnly(2020, 1, 1), 400, out var advisory);

        Assert.Null(advisory);
        Assert.Equal(3, result.Count);
        Assert.Equal(new DateOnly(2026, 8, 10), result[0].Date);
        Assert.Equal(404.92m, result[^1].Value);
    }

    [Fact]
    public void Observations_before_the_cutoff_are_dropped()
    {
        var result = AlphaVantageClient.Parse(Series, new DateOnly(2026, 8, 12), 400, out _);

        var only = Assert.Single(result);
        Assert.Equal(new DateOnly(2026, 8, 12), only.Date);
    }

    /// <summary>Newest kept, not oldest — a trend has no use for the far past.</summary>
    [Fact]
    public void The_cap_keeps_the_most_recent_sessions()
    {
        var result = AlphaVantageClient.Parse(Series, new DateOnly(2020, 1, 1), 2, out _);

        Assert.Equal(2, result.Count);
        Assert.Equal(new DateOnly(2026, 8, 11), result[0].Date);
        Assert.Equal(new DateOnly(2026, 8, 12), result[^1].Date);
    }

    /// <summary>
    /// Alpha Vantage answers HTTP 200 for a throttle and for a bad symbol alike,
    /// putting the reason in a prose field instead of the series. Treating that
    /// as an empty result would let a sync report "no new data" for a call that
    /// returned none at all — so the parser hands the advisory back and the
    /// client turns it into a failure.
    /// </summary>
    [Theory]
    [InlineData("""{"Information":"Please consider spreading out your free API requests"}""")]
    [InlineData("""{"Note":"Thank you for using Alpha Vantage"}""")]
    [InlineData("""{"Error Message":"Invalid API call."}""")]
    public void Advisory_payloads_are_reported_not_swallowed(string json)
    {
        var result = AlphaVantageClient.Parse(json, new DateOnly(2020, 1, 1), 400, out var advisory);

        Assert.Empty(result);
        Assert.False(string.IsNullOrWhiteSpace(advisory));
    }

    [Fact]
    public void An_unrecognised_payload_still_reports_an_advisory()
    {
        var result = AlphaVantageClient.Parse("""{"something":"else"}""", new DateOnly(2020, 1, 1), 400, out var advisory);

        Assert.Empty(result);
        Assert.NotNull(advisory);
    }
}
