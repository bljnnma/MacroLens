using Scorecard.Api.Domain;
using Scorecard.Api.Features.Ingestion;
using Scorecard.Api.Infrastructure.Database.Seed;
using Xunit;

namespace Scorecard.Api.Tests.Ingestion;

/// <summary>
/// When a reading became PUBLIC, which is not the same question as which period
/// it covers.
///
/// The scoring loader ignores any release stamped in the future, so this one
/// value decides whether the engine can see a print at all. Stamp it too late
/// and the score silently runs a week behind the screen showing the same data.
/// </summary>
public class PublicationStampTests
{
    private static IndicatorSource Source(SyncCadence cadence, int? lag = null) =>
        new() { Cadence = cadence, PublicationLagDays = lag };

    private static DateOnly Stamp(DateOnly period, IndicatorSource source) =>
        DateOnly.FromDateTime(SyncReleasesHandler.PublishedAt(period, source).UtcDateTime);

    /// <summary>
    /// The defect, in the numbers it was found with. The CFTC report as of
    /// Tuesday 2026-08-18 published on Friday the 21st. Stamped at the generic
    /// weekly period end it read 2026-08-24 — a Monday — so on Sunday the 23rd
    /// the board showed NASDAQ at -12.1K while the engine still scored -42.9K
    /// from the week before.
    /// </summary>
    [Fact]
    public void A_cftc_report_is_public_on_the_friday_not_the_following_monday()
    {
        var tuesday = new DateOnly(2026, 8, 18);

        var withLag = Stamp(tuesday, Source(SyncCadence.Weekly, SeedData.CftcPublicationLagDays));
        var withoutLag = Stamp(tuesday, Source(SyncCadence.Weekly));

        Assert.Equal(new DateOnly(2026, 8, 21), withLag);
        Assert.Equal(DayOfWeek.Friday, withLag.DayOfWeek);

        // The behaviour being replaced, pinned so the regression is legible.
        Assert.Equal(new DateOnly(2026, 8, 24), withoutLag);
    }

    /// <summary>
    /// Jobless claims are the counter-example that forced this onto the SOURCE
    /// rather than the cadence: same weekly rhythm, different schedule. The week
    /// ending Saturday is published the following Thursday.
    /// </summary>
    [Fact]
    public void Jobless_claims_use_their_own_schedule_not_the_cftc_one()
    {
        var saturday = new DateOnly(2026, 8, 15);
        var stamped = Stamp(saturday, Source(SyncCadence.Weekly, 5));

        Assert.Equal(new DateOnly(2026, 8, 20), stamped);
        Assert.Equal(DayOfWeek.Thursday, stamped.DayOfWeek);
    }

    /// <summary>
    /// Sources without a declared schedule keep the period-end default. The
    /// override is opt-in precisely so adding it cannot move a monthly or
    /// quarterly series nobody examined.
    /// </summary>
    [Theory]
    [InlineData(SyncCadence.Monthly, 2026, 8, 1, 2026, 8, 31)]
    [InlineData(SyncCadence.Quarterly, 2026, 4, 1, 2026, 6, 30)]
    [InlineData(SyncCadence.Daily, 2026, 8, 18, 2026, 8, 18)]
    public void Without_a_declared_lag_the_period_end_still_applies(
        SyncCadence cadence, int y, int m, int d, int ey, int em, int ed)
    {
        Assert.Equal(
            new DateOnly(ey, em, ed),
            Stamp(new DateOnly(y, m, d), Source(cadence)));
    }

    /// <summary>
    /// Every CFTC source must carry the lag. One that missed it would reopen the
    /// disagreement for that market alone, which is far harder to notice than
    /// all of them being wrong together.
    /// </summary>
    [Fact]
    public void Every_cftc_source_declares_the_publication_lag()
    {
        var offenders = SeedData.AllReleaseSources()
            .Where(s => s.Provider == DataSource.Cftc)
            .Where(s => s.PublicationLagDays != SeedData.CftcPublicationLagDays)
            .Select(s => s.Currency)
            .ToArray();

        Assert.Empty(offenders);
    }

    /// <summary>
    /// A stamp must never run AHEAD of the period it describes. Too late merely
    /// delays a factor; too early would score a number before anyone could have
    /// traded on it, which is the one error this model must not make.
    /// </summary>
    [Fact]
    public void No_source_is_ever_stamped_before_its_period()
    {
        var period = new DateOnly(2026, 8, 18);

        foreach (var seed in SeedData.AllReleaseSources())
        {
            var stamped = Stamp(period, Source(seed.Cadence, seed.PublicationLagDays));
            Assert.True(
                stamped >= period,
                $"{seed.IndicatorCode}/{seed.Currency} stamped {stamped} before its period {period}.");
        }
    }
}
