using Microsoft.EntityFrameworkCore;
using Scorecard.Api.Domain;
using Scorecard.Api.Infrastructure.Database;
using Scorecard.Api.Infrastructure.Providers;
using Scorecard.Api.Scoring.Contributors;
using Scorecard.Api.Shared;

namespace Scorecard.Api.Features.Ingestion;

public sealed record SyncCotResult(
    string Code,
    string Market,
    int Fetched,
    int Inserted,
    int Updated,
    DateOnly? LatestReport);

public sealed record SyncCotResponse(IReadOnlyList<SyncCotResult> Markets, DateTimeOffset SyncedAt);

/// <summary>
/// Stores the raw long and short legs of each weekly COT report.
///
/// Runs alongside the release sync rather than inside it, because the two write
/// different shapes: the release path is generic over every provider and
/// persists exactly one number per period, while this one persists a pair. The
/// alternative — two nullable COT-only columns bolted onto indicator_releases —
/// would have put provider-specific fields on the table the scoring loader
/// reads, and the engine's input is deliberately one column wide.
///
/// The market names are NOT duplicated here: both paths read the same seeded
/// <see cref="IndicatorSource"/> rows, so a renamed CFTC contract is still a
/// one-line seed change and the two tables cannot end up describing different
/// contracts.
/// </summary>
public sealed class SyncCotReportsHandler(
    AppDbContext db,
    CftcClient cftc,
    ILogger<SyncCotReportsHandler> logger)
{
    /// <summary>
    /// Eight years, matching the reach the release sync gives a weekly source
    /// (FredOptions.HistoryDays × 4). The two tables describe the same reports;
    /// letting this one run deeper would put rows in the table that the net
    /// chart above it cannot draw.
    /// </summary>
    private const int HistoryYears = 8;

    public async Task<SyncCotResponse> HandleAsync(
        string? indicatorCode, string? code, CancellationToken ct)
    {
        var query = db.IndicatorSources
            .Include(s => s.Indicator)
            .Where(s => s.IsEnabled
                        && s.Provider == DataSource.Cftc
                        && s.Indicator!.FactorCode == FactorCodes.Cot);

        if (!string.IsNullOrWhiteSpace(indicatorCode))
            query = query.Where(s => s.Indicator!.Code == indicatorCode);

        if (!string.IsNullOrWhiteSpace(code))
            query = query.Where(s => s.CurrencyCode == code);

        var sources = await query.ToListAsync(ct);
        var results = new List<SyncCotResult>(sources.Count);

        var from = DateOnly.FromDateTime(DateTime.UtcNow).AddYears(-HistoryYears);

        foreach (var source in sources)
        {
            var result = await SyncOneAsync(source, from, ct);
            if (result is not null) results.Add(result);
        }

        return new SyncCotResponse(results, DateTimeOffset.UtcNow);
    }

    private async Task<SyncCotResult?> SyncOneAsync(
        IndicatorSource source, DateOnly from, CancellationToken ct)
    {
        var readings = await cftc.GetReadingsAsync(source.ProviderSeriesId, from, ct);

        if (readings.Count == 0)
        {
            // Same rule the release sync applies: an empty answer leaves the
            // stored history alone. Wiping five years of chart because one
            // fetch came back blank would turn a transient provider blip into
            // permanent data loss.
            logger.LogWarning(
                "No COT readings for {Code} from {Market}; leaving stored reports alone.",
                source.CurrencyCode, source.ProviderSeriesId);
            return null;
        }

        var existing = await db.CotReports
            .Where(r => r.Code == source.CurrencyCode)
            .ToDictionaryAsync(r => r.ReportDate, ct);

        var inserted = 0;
        var updated = 0;

        foreach (var reading in readings)
        {
            if (existing.TryGetValue(reading.Date, out var row))
            {
                // A CFTC restatement republishes the same Tuesday with new
                // counts, so an existing row is corrected in place.
                if (row.NoncommercialLong == reading.Long && row.NoncommercialShort == reading.Short)
                    continue;

                row.NoncommercialLong = reading.Long;
                row.NoncommercialShort = reading.Short;
                row.SourceRef = source.ProviderSeriesId;
                row.ImportedAt = DateTimeOffset.UtcNow;
                updated++;
                continue;
            }

            db.CotReports.Add(new CotReport
            {
                Id = Guid.NewGuid(),
                Code = source.CurrencyCode,
                ReportDate = reading.Date,
                NoncommercialLong = reading.Long,
                NoncommercialShort = reading.Short,
                Source = DataSource.Cftc,
                SourceRef = source.ProviderSeriesId,
                ImportedAt = DateTimeOffset.UtcNow
            });
            inserted++;
        }

        await db.SaveChangesAsync(ct);

        return new SyncCotResult(
            source.CurrencyCode, source.ProviderSeriesId,
            readings.Count, inserted, updated, readings[^1].Date);
    }
}

public sealed class SyncCotReportsEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/api/v1/admin/cot/sync", async (
                SyncCotReportsHandler handler, string? indicatorCode, string? code, CancellationToken ct) =>
            Results.Ok(await handler.HandleAsync(indicatorCode, code, ct)))
            .WithName("SyncCotReports")
            .WithTags("Admin")
            .Produces<SyncCotResponse>();
}
