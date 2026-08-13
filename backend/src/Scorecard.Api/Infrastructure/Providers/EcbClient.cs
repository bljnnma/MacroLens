using Microsoft.Extensions.Options;

namespace Scorecard.Api.Infrastructure.Providers;

public sealed class EcbOptions
{
    public const string SectionName = "Ecb";
    public string BaseUrl { get; set; } = "https://data-api.ecb.europa.eu/";

    /// <summary>
    /// Serves both callers: 400 daily closes is well over a year for the trend
    /// factor, and 400 MONTHLY closes is thirty-three years — more than the
    /// dataflow holds — so seasonality gets everything back to 1999.
    /// </summary>
    public int LastObservations { get; set; } = 400;
}

/// <summary>
/// Reads the ECB's daily euro reference rates (EXR dataflow). Free, no key,
/// published every TARGET2 business day around 16:00 CET — which makes it the
/// freshest free source of FX closes there is.
///
/// This client exists because FRED's currency pairs could not do the job: the
/// probe found every DEX* series pinned to the H.10's WEEKLY publication, up to
/// ten days stale — fatal for a 3-day moving average. (The same probe run in
/// C3b killed this provider's OWN inflation series, ECB ICP, discontinued
/// 2026-02. Providers are neither good nor bad; datasets are.)
/// </summary>
/// <remarks>
/// <c>seriesId</c> encoding: an EXR series key such as <c>D.USD.EUR.SP00.A</c> —
/// daily, USD per EUR, spot. Rates are all quoted against the euro, so
/// non-euro pairs are built by the <c>Ratio</c> transform from two keys.
/// Verified live 2026-08-10: all seven currencies current through 2026-08-07.
/// </remarks>
public sealed class EcbClient(HttpClient http, IOptions<EcbOptions> options, ILogger<EcbClient> logger)
    : IReleaseProvider
{
    private readonly EcbOptions _options = options.Value;

    public Domain.DataSource Provider => Domain.DataSource.Ecb;

    public bool IsConfigured => true;

    public async Task<IReadOnlyList<ProviderObservation>> GetObservationsAsync(
        string seriesId, DateOnly from, CancellationToken ct = default)
    {
        var url = $"service/data/EXR/{Uri.EscapeDataString(seriesId)}" +
                  $"?format=csvdata&lastNObservations={_options.LastObservations}";

        var csv = await http.GetStringAsync(url, ct);
        var lines = csv.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (lines.Length < 2) return [];

        var header = SdmxCsv.SplitRow(lines[0]);
        var timeIdx = SdmxCsv.ColumnIndex(header, "TIME_PERIOD");
        var valueIdx = SdmxCsv.ColumnIndex(header, "OBS_VALUE");

        var result = new List<ProviderObservation>();
        foreach (var line in lines.Skip(1))
        {
            var cells = SdmxCsv.SplitRow(line);
            if (cells.Count <= Math.Max(timeIdx, valueIdx)) continue;

            var period = SdmxCsv.ParsePeriod(cells[timeIdx]);
            if (period is null || period < from) continue;

            if (!decimal.TryParse(cells[valueIdx], System.Globalization.NumberStyles.Any,
                    System.Globalization.CultureInfo.InvariantCulture, out var value))
                continue;

            result.Add(new ProviderObservation(period.Value, value));
        }

        logger.LogInformation("ECB {SeriesId}: {Count} usable observations.", seriesId, result.Count);
        return result;
    }
}
