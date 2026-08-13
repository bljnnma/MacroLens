using System.Globalization;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;

namespace Scorecard.Api.Infrastructure.Providers;

public sealed class CftcOptions
{
    public const string SectionName = "Cftc";
    public string BaseUrl { get; set; } = "https://publicreporting.cftc.gov/";

    /// <summary>
    /// Socrata dataset id for the legacy futures-only COT report. Legacy rather
    /// than TFF because its non-commercial split is the series every COT chart
    /// a trader has ever seen, and it goes back to 1986.
    /// </summary>
    public string DatasetId { get; set; } = "6dca-aqww";
}

/// <summary>
/// Reads weekly Commitments of Traders positioning from the CFTC's public
/// Socrata API. Free, official, no key required.
/// </summary>
/// <remarks>
/// <c>seriesId</c> encoding: the EXACT <c>market_and_exchange_names</c> value,
/// e.g. <c>EURO FX - CHICAGO MERCANTILE EXCHANGE</c>. Exact, because the CFTC
/// renames contracts without notice and the old name keeps answering with
/// frozen data: <c>U.S. DOLLAR INDEX - ICE FUTURES U.S.</c> stopped at
/// 2022-02-01 and the same contract lives on as <c>USD INDEX - ICE FUTURES
/// U.S.</c>. A prefix match would have picked the corpse. Verified against the
/// live API on 2026-08-09 — every seeded name answered with the 2026-08-04
/// report.
///
/// The observation date is the report's AS-OF Tuesday. Publication is the
/// following Friday, so the generic weekly period-end stamp (Tuesday + 6 days)
/// overshoots the true release by one business day — acceptable, and
/// consistent with how every other provider's period is stamped.
///
/// The value is net non-commercial positioning (longs minus shorts) in
/// THOUSANDS of contracts, matching the indicator's unit. Contract counts are
/// not comparable across markets, and do not need to be: the normalizer ranks
/// each currency against its own history, never against another market's.
/// </remarks>
public sealed class CftcClient(HttpClient http, IOptions<CftcOptions> options, ILogger<CftcClient> logger)
    : IReleaseProvider
{
    private readonly CftcOptions _options = options.Value;

    public Domain.DataSource Provider => Domain.DataSource.Cftc;

    /// <summary>No credentials exist to be missing.</summary>
    public bool IsConfigured => true;

    public async Task<IReadOnlyList<ProviderObservation>> GetObservationsAsync(
        string seriesId, DateOnly from, CancellationToken ct = default) =>
        ToObservations(await GetReadingsAsync(seriesId, from, ct));

    /// <summary>
    /// The same weekly rows, with both legs intact rather than collapsed to a
    /// net. The scoring engine has no use for these — a chart does: a net of
    /// zero looks identical whether nobody is positioned or both sides are
    /// maximally committed, and only the legs tell those apart.
    /// </summary>
    public async Task<IReadOnlyList<CotReading>> GetReadingsAsync(
        string seriesId, DateOnly from, CancellationToken ct = default)
    {
        // Socrata SoQL string literals escape a quote by doubling it.
        var market = seriesId.Replace("'", "''");
        var where = $"market_and_exchange_names='{market}' AND report_date_as_yyyy_mm_dd>='{from:yyyy-MM-dd}'";

        var url = $"resource/{_options.DatasetId}.json" +
                  "?$select=report_date_as_yyyy_mm_dd,noncomm_positions_long_all,noncomm_positions_short_all" +
                  $"&$where={Uri.EscapeDataString(where)}" +
                  "&$order=report_date_as_yyyy_mm_dd%20ASC" +
                  "&$limit=2000";

        var rows = await http.GetFromJsonAsync<List<CftcRow>>(url, ct) ?? [];
        var result = ToReadings(rows);

        logger.LogInformation(
            "CFTC {Market}: {Usable} usable of {Total} rows.",
            seriesId, result.Count, rows.Count);

        return result;
    }

    /// <summary>Pure so the parsing is testable without HTTP.</summary>
    internal static List<CotReading> ToReadings(IEnumerable<CftcRow> rows)
    {
        var result = new List<CotReading>();

        foreach (var row in rows)
        {
            if (!TryParseDate(row.ReportDate, out var date)) continue;
            if (!TryParseContracts(row.Long, out var longs)) continue;
            if (!TryParseContracts(row.Short, out var shorts)) continue;

            result.Add(new CotReading(date, longs, shorts));
        }

        return result;
    }

    /// <summary>
    /// Net non-commercial positioning in THOUSANDS of contracts — the unit the
    /// indicator declares and the only shape the scoring engine sees.
    /// </summary>
    internal static List<ProviderObservation> ToObservations(IEnumerable<CotReading> readings) =>
        readings.Select(r => new ProviderObservation(r.Date, (r.Long - r.Short) / 1000m)).ToList();

    /// <summary>
    /// Contracts are whole positions. Parsed through decimal because Socrata
    /// occasionally serialises an integer column as "76663.0", which
    /// <c>int.TryParse</c> rejects outright — a silently dropped week.
    /// </summary>
    private static bool TryParseContracts(string? raw, out int contracts)
    {
        contracts = 0;
        if (!decimal.TryParse(raw, NumberStyles.Any, CultureInfo.InvariantCulture, out var value)) return false;

        contracts = (int)Math.Round(value, MidpointRounding.AwayFromZero);
        return true;
    }

    private static bool TryParseDate(string? raw, out DateOnly date)
    {
        date = default;
        if (string.IsNullOrWhiteSpace(raw)) return false;

        // Arrives as "2026-08-04T00:00:00.000"; the date part is all that is real.
        return DateOnly.TryParseExact(
            raw.Length >= 10 ? raw[..10] : raw,
            "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
    }

    /// <summary>One week's non-commercial legs, in contracts.</summary>
    public sealed record CotReading(DateOnly Date, int Long, int Short);

    internal sealed record CftcRow(
        [property: JsonPropertyName("report_date_as_yyyy_mm_dd")] string? ReportDate,
        [property: JsonPropertyName("noncomm_positions_long_all")] string? Long,
        [property: JsonPropertyName("noncomm_positions_short_all")] string? Short);
}
