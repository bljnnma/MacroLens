using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Scorecard.Api.Migrations
{
    /// <summary>
    /// Removes the gold closes banked from gold-api.com before the source moved
    /// to Alpha Vantage's GLD.
    ///
    /// Not housekeeping — a correctness fix. Spot gold prints around 4,300 and
    /// GLD around 400, so a single surviving spot row inside the GLD series
    /// would drag the 3-day average roughly ten-fold and hand the trend factor a
    /// crossover that never happened. The ordinary supersede path could not do
    /// it: SyncReleases only clears rows whose source is Manual, precisely so
    /// that real provider data is never deleted by accident.
    /// </summary>
    public partial class PurgeGoldApiTrendCloses : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // DataSource.GoldApi = 10.
            migrationBuilder.Sql("""
                DELETE FROM indicator_releases r
                USING indicators i
                WHERE r.indicator_id = i.id
                  AND i.code = 'TREND'
                  AND r.currency_code = 'XAUUSD'
                  AND r.source = 10;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Deleted observations cannot be reconstructed, and re-inserting a
            // guess would be worse than the gap.
        }
    }
}
