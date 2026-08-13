namespace Scorecard.Api.Domain;

public class IndicatorRelease
{
    public Guid Id { get; set; }
    public Guid IndicatorId { get; set; }
    public Indicator? Indicator { get; set; }

    /// <summary>
    /// Currency, not country: scoring cares about the currency a release moves.
    /// Eurozone CPI is one release for EUR, not twenty country rows.
    /// </summary>
    public string CurrencyCode { get; set; } = string.Empty;

    /// <summary>The period the data describes, distinct from when it was published.</summary>
    public DateOnly Period { get; set; }

    /// <summary>Null until the number actually lands — the calendar entry exists first.</summary>
    public decimal? Actual { get; set; }
    public decimal? Forecast { get; set; }
    public decimal? Previous { get; set; }

    /// <summary>0 = initial print; increments on restatement.</summary>
    public int Revision { get; set; }

    public DataSource Source { get; set; } = DataSource.Manual;

    /// <summary>External id or URL — the audit trail back to the provider.</summary>
    public string? SourceRef { get; set; }

    public DateTimeOffset ReleasedAt { get; set; }
    public DateTimeOffset ImportedAt { get; set; }
}

/// <summary>
/// One weekly Commitments of Traders line, kept in RAW CONTRACTS.
///
/// The scoring engine only ever needs the net, and gets it from
/// <see cref="IndicatorRelease"/> in thousands. This table exists for the
/// reader, not the engine: a net of −12.4K says nothing about whether the
/// crowd is thinly positioned on both sides or heavily long against an even
/// heavier short, and that difference is most of what a COT chart is for.
///
/// Deliberately NOT folded into IndicatorRelease. That table is generic over
/// every provider and carries one number per period; two COT-only columns on it
/// would be null for ninety-odd percent of its rows and would tempt the scoring
/// loader into reading them. The engine's input stays exactly one column wide.
/// </summary>
public class CotReport
{
    public Guid Id { get; set; }

    /// <summary>
    /// Currency or instrument code — the same key
    /// <see cref="IndicatorRelease.CurrencyCode"/> uses, so a row here joins to
    /// the net series without a mapping table.
    /// </summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>The report's as-of Tuesday, matching the release's period stamp.</summary>
    public DateOnly ReportDate { get; set; }

    /// <summary>Non-commercial (speculative) open longs, in contracts.</summary>
    public int NoncommercialLong { get; set; }

    /// <summary>Non-commercial open shorts, in contracts.</summary>
    public int NoncommercialShort { get; set; }

    public DataSource Source { get; set; } = DataSource.Cftc;

    /// <summary>The exact CFTC market name the row came from — the audit trail.</summary>
    public string? SourceRef { get; set; }

    public DateTimeOffset ImportedAt { get; set; }
}

public class SeriesObservation
{
    public Guid Id { get; set; }
    public Guid SeriesId { get; set; }
    public MarketSeries? Series { get; set; }
    public DateTimeOffset ObservedAt { get; set; }
    public decimal Value { get; set; }
    public DataSource Source { get; set; } = DataSource.Manual;
}
