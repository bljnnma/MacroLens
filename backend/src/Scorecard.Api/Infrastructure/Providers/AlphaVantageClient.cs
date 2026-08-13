using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace Scorecard.Api.Infrastructure.Providers;

public sealed class AlphaVantageOptions
{
    public const string SectionName = "AlphaVantage";
    public string ApiKey { get; set; } = string.Empty;
    public string BaseUrl { get; set; } = "https://www.alphavantage.co/";

    /// <summary>
    /// Trailing sessions to keep. Above what the free tier returns anyway, so
    /// it only bounds growth if the plan ever changes.
    /// </summary>
    public int MaxObservations { get; set; } = 400;

    /// <summary>
    /// <c>compact</c> (100 sessions) or <c>full</c>. Compact is not a choice —
    /// <c>full</c> became a premium feature for TIME_SERIES_DAILY, and the free
    /// key is answered with an advisory instead of data. Probed 2026-08-13.
    ///
    /// 100 sessions is roughly five months: ample for the 14-day averages the
    /// factor scores from, and short of the 261-point detail chart only until
    /// daily syncing has run long enough to fill it — the store keeps every
    /// close, this only bounds each fetch.
    /// </summary>
    public string OutputSize { get; set; } = "compact";
}

/// <summary>
/// Closes from Alpha Vantage's <c>TIME_SERIES_DAILY</c> and
/// <c>TIME_SERIES_MONTHLY</c>. Free key, 25 requests per day — ample for two
/// series polled once a day.
/// </summary>
/// <remarks>
/// <c>seriesId</c> encoding: a listed ticker for daily closes (<c>GLD</c>), or
/// <c>monthly:TICKER</c> for month-end closes — the same dataset-qualified
/// shape the Eurostat and OECD clients use.
///
/// The monthly function escapes the premium gate that limits the daily one to
/// 100 sessions: it returns two decades in a single free call, which is what
/// makes seasonality measurable at all.
///
/// Used for gold, and only after the probe closed every alternative: Alpha
/// Vantage has no spot gold at all (XAU is absent from its 157-currency
/// physical list, both FX_DAILY directions reject it, and its commodity
/// endpoints stop at copper), FRED's LBMA series were withdrawn, the ECB's EXR
/// carries no XAU, and Stooq now sits behind a proof-of-work wall.
///
/// GLD is therefore a labelled proxy, and it was measured rather than assumed
/// (2026-08-13, 100 shared sessions against COMEX futures):
/// <list type="bullet">
/// <item>14-day SMA levels — the statistic this factor actually reads —
/// correlate at <b>0.9999</b>;</item>
/// <item>the GLD/futures ratio holds a 0.535% coefficient of variation;</item>
/// <item>daily returns correlate at only 0.88, which is a snapshot-time
/// artefact rather than tracking error: the lag-1 correlation is −0.09, so the
/// noise is same-day and averages out inside any multi-day window.</item>
/// </list>
/// The price it prints is roughly a tenth of spot gold, so every surface that
/// shows it must name the source — the same rule the Fed-broad dollar index
/// taught.
/// </remarks>
public sealed class AlphaVantageClient(
    HttpClient http,
    IOptions<AlphaVantageOptions> options,
    ILogger<AlphaVantageClient> logger) : IReleaseProvider
{
    private readonly AlphaVantageOptions _options = options.Value;

    public Domain.DataSource Provider => Domain.DataSource.AlphaVantage;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(_options.ApiKey);

    public async Task<IReadOnlyList<ProviderObservation>> GetObservationsAsync(
        string seriesId, DateOnly from, CancellationToken ct = default)
    {
        if (!IsConfigured)
            throw new InvalidOperationException("AlphaVantage:ApiKey is not configured.");

        var monthly = seriesId.StartsWith("monthly:", StringComparison.OrdinalIgnoreCase);
        var symbol = monthly ? seriesId["monthly:".Length..] : seriesId;

        var url = $"query?function={(monthly ? "TIME_SERIES_MONTHLY" : "TIME_SERIES_DAILY")}" +
                  $"&symbol={Uri.EscapeDataString(symbol)}" +
                  // outputsize is meaningless for the monthly function, which
                  // always returns everything.
                  (monthly ? "" : $"&outputsize={Uri.EscapeDataString(_options.OutputSize)}") +
                  $"&apikey={Uri.EscapeDataString(_options.ApiKey)}";

        // Never log the URL: the key rides in the query string, exactly as it
        // does for FRED.
        var json = await http.GetStringAsync(url, ct);

        // Monthly history is the point of the monthly call, so it is not capped.
        var cap = monthly ? int.MaxValue : _options.MaxObservations;
        var parsed = Parse(json, from, cap, out var advisory);

        if (advisory is not null)
        {
            // Throttle and error payloads arrive with HTTP 200 and no series.
            // Returning an empty list would let the sync record "no new data"
            // for a call that never delivered any.
            logger.LogError("Alpha Vantage {SeriesId} returned no series: {Advisory}", seriesId, advisory);
            throw new HttpRequestException($"Alpha Vantage returned no series for {seriesId}: {advisory}");
        }

        logger.LogInformation("Alpha Vantage {SeriesId}: {Count} usable closes.", seriesId, parsed.Count);
        return parsed;
    }

    /// <summary>Pure, so the response shape is testable without a key or a network.</summary>
    internal static List<ProviderObservation> Parse(
        string json, DateOnly from, int maxObservations, out string? advisory)
    {
        advisory = null;

        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        if (!root.TryGetProperty("Time Series (Daily)", out var series)
            && !root.TryGetProperty("Monthly Time Series", out series))
        {
            // "Error Message" for a bad symbol, "Information"/"Note" when the
            // rate limit bites — all three carry HTTP 200.
            foreach (var name in (string[])["Error Message", "Information", "Note"])
            {
                if (root.TryGetProperty(name, out var message))
                {
                    advisory = message.GetString();
                    return [];
                }
            }

            advisory = "response contained no time series";
            return [];
        }

        var result = new List<ProviderObservation>();

        foreach (var day in series.EnumerateObject())
        {
            if (!DateOnly.TryParseExact(day.Name, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out var date))
                continue;

            if (date < from) continue;

            if (!day.Value.TryGetProperty("4. close", out var closeElement)) continue;

            if (!decimal.TryParse(closeElement.GetString(), NumberStyles.Any,
                    CultureInfo.InvariantCulture, out var close) || close <= 0m)
                continue;

            result.Add(new ProviderObservation(date, close));
        }

        return result
            .OrderBy(o => o.Date)
            .TakeLast(maxObservations)
            .ToList();
    }
}
