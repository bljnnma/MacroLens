using Scorecard.Api.Domain;
using Scorecard.Api.Features.Heatmap;
using Scorecard.Api.Infrastructure.Database.Seed;
using Xunit;

namespace Scorecard.Api.Tests.Heatmap;

/// <summary>
/// The grouped header spans a run of adjacent columns. If the server ever
/// returns a category's factors split apart, the client draws two headers with
/// the same name — or worse, one header sitting over columns that belong to a
/// different group.
/// </summary>
public class HeatmapGroupingTests
{
    private static Factor Factor(string code, FactorCategory category, int order) =>
        new() { Code = code, Category = category, DisplayOrder = order };

    [Fact]
    public void Every_category_occupies_one_unbroken_run()
    {
        // The real seed, not a tidy fixture: its DisplayOrder deliberately
        // interleaves categories (RATE=1 and YIELD=8 are both policy), which is
        // exactly the arrangement that made this function necessary.
        var arranged = HeatmapGroups.Arrange(SeedData.Factors());

        var seen = new HashSet<FactorCategory>();
        FactorCategory? current = null;

        foreach (var factor in arranged)
        {
            if (factor.Category == current) continue;

            Assert.True(
                seen.Add(factor.Category),
                $"{factor.Category} appears in more than one run; {factor.Code} reopens it.");

            current = factor.Category;
        }
    }

    [Fact]
    public void Groups_follow_the_declared_order()
    {
        var ranks = HeatmapGroups.Arrange(SeedData.Factors())
            .Select(f => HeatmapGroups.Rank(f.Category))
            .ToList();

        Assert.Equal(ranks.OrderBy(r => r), ranks);
    }

    /// <summary>
    /// DisplayOrder still decides inside a group — it is overridden for
    /// grouping, not discarded.
    /// </summary>
    [Fact]
    public void Display_order_still_ranks_columns_within_a_group()
    {
        var growth = HeatmapGroups.Arrange(SeedData.Factors())
            .Where(f => f.Category == FactorCategory.Growth)
            .Select(f => f.DisplayOrder)
            .ToList();

        Assert.NotEmpty(growth);
        Assert.Equal(growth.OrderBy(o => o), growth);
    }

    /// <summary>
    /// A category nobody thought to list must land in a trailing group rather
    /// than throw — a new factor should degrade the header, not the endpoint.
    /// </summary>
    [Fact]
    public void An_unlisted_category_sorts_last_instead_of_failing()
    {
        var unlisted = Enum.GetValues<FactorCategory>()
            .Except(HeatmapGroups.Order)
            .Cast<FactorCategory?>()
            .FirstOrDefault();

        // Every category is currently grouped; synthesize one so the guard is
        // still exercised if that stops being true.
        var stranger = unlisted ?? (FactorCategory)99;

        var arranged = HeatmapGroups.Arrange([
            Factor("NEW", stranger, 0),
            Factor("TREND", FactorCategory.Technical, 10)
        ]);

        Assert.Equal("TREND", arranged[0].Code);
        Assert.Equal("NEW", arranged[1].Code);
    }
}
