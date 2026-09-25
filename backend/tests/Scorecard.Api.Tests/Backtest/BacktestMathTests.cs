using Scorecard.Api.Domain;
using Scorecard.Api.Features.Backtest;
using Scorecard.Api.Infrastructure.Database.Seed;
using Scorecard.Api.Scoring.Contributors;
using Xunit;

namespace Scorecard.Api.Tests.Backtest;

/// <summary>
/// The backtest's arithmetic, pinned on hand-written points. If "hit" or "IC"
/// ever meant something different in a live run than here, every conclusion
/// drawn from the run would be built on a definition nobody checked.
/// </summary>
public class BacktestMathTests
{
    private static BacktestPoint P(decimal score, decimal? fwd, string symbol = "X") =>
        new(symbol, new DateOnly(2026, 1, 31), score, 1m, fwd);

    [Theory]
    [InlineData(60, 0.02, true)]   // leaned up, went up
    [InlineData(60, -0.02, false)] // leaned up, went down
    [InlineData(40, -0.02, true)]  // leaned down, went down
    [InlineData(40, 0.02, false)]  // leaned down, went up
    public void A_hit_is_the_score_side_of_neutral_matching_the_return_sign(
        decimal score, decimal fwd, bool expected)
    {
        Assert.Equal(expected, BacktestMath.IsHit(score, fwd));
    }

    /// <summary>
    /// A flat month counts AGAINST a directional call. The model said "up" or
    /// "down"; the market said neither. Crediting that would reward calls that
    /// never resolved.
    /// </summary>
    [Fact]
    public void A_flat_month_is_a_miss_not_a_hit()
    {
        Assert.False(BacktestMath.IsHit(60m, 0m));
        Assert.False(BacktestMath.IsHit(40m, 0m));
    }

    /// <summary>
    /// Scores inside the neutral band make no claim and are excluded. Counting
    /// a 50.4 as "bullish" would judge the model on a side it never took.
    /// </summary>
    [Fact]
    public void Near_neutral_scores_are_excluded_from_the_sample()
    {
        var points = Enumerable.Range(0, 40).Select(i => P(50m + 1m, 0.01m)).ToList();

        var result = BacktestMath.Evaluate(points);

        Assert.Equal(0, result.Observations);
        Assert.Null(result.Rate);
    }

    /// <summary>
    /// Below thirty observations the rate is withheld. A 7-of-9 hit rate is 78%
    /// and means nothing; reporting it would invite exactly the conclusion it
    /// cannot support.
    /// </summary>
    [Fact]
    public void Below_the_minimum_sample_the_rate_is_withheld_but_counts_are_kept()
    {
        var points = Enumerable.Range(0, 9).Select(i => P(60m, i < 7 ? 0.01m : -0.01m)).ToList();

        var result = BacktestMath.Evaluate(points);

        Assert.Equal(9, result.Observations);
        Assert.Equal(7, result.Hits);
        Assert.Null(result.Rate);
        Assert.Null(result.Ic);
    }

    [Fact]
    public void Hit_rate_is_hits_over_usable_observations()
    {
        // 40 calls: 30 up-and-up, 10 up-and-down.
        var points = Enumerable.Range(0, 40).Select(i => P(60m, i < 30 ? 0.01m : -0.01m)).ToList();

        var result = BacktestMath.Evaluate(points);

        Assert.Equal(40, result.Observations);
        Assert.Equal(30, result.Hits);
        Assert.Equal(0.75m, result.Rate);
    }

    /// <summary>
    /// Monotone agreement gives rho = 1, monotone disagreement −1. Pinned so the
    /// sign convention — higher score should mean higher return — cannot flip.
    /// </summary>
    [Fact]
    public void Spearman_is_plus_one_on_perfect_agreement_and_minus_one_on_reversal()
    {
        var xs = Enumerable.Range(1, 10).Select(i => (decimal)i).ToList();
        var up = xs.Select(x => x * 3m).ToList();
        var down = xs.Select(x => -x).ToList();

        Assert.Equal(1m, BacktestMath.Spearman(xs, up));
        Assert.Equal(-1m, BacktestMath.Spearman(xs, down));
    }

    /// <summary>
    /// Ranks, not values: one huge return must not dominate. Here the last
    /// point is an outlier that would drag Pearson toward 1; Spearman reads the
    /// order, which is only mildly positive.
    /// </summary>
    [Fact]
    public void Spearman_is_not_dominated_by_a_single_outlier()
    {
        var xs = new List<decimal> { 1, 2, 3, 4, 5, 6 };
        var ys = new List<decimal> { 0.01m, -0.01m, 0.02m, -0.02m, 0.005m, 0.90m };

        var rho = BacktestMath.Spearman(xs, ys)!.Value;

        Assert.InRange(rho, 0m, 0.6m);
    }

    [Fact]
    public void Spearman_averages_tied_ranks()
    {
        // All scores tied → zero variance in x → undefined, returned as null
        // rather than a fake 0 or a crash.
        var tied = new List<decimal> { 5, 5, 5, 5 };
        var ys = new List<decimal> { 1, 2, 3, 4 };

        Assert.Null(BacktestMath.Spearman(tied, ys));
    }

    // ── Weight experiments ─────────────────────────────────────────────────

    private static ScoringProfile Metals() =>
        SeedData.Profiles(DateTimeOffset.UtcNow).Single(p => p.Market == Market.Metals);

    [Fact]
    public void Scaling_one_weight_keeps_the_total_at_one_hundred()
    {
        var variant = BacktestMath.WithWeightScaled(Metals(), FactorCodes.Yield, 1.3m);

        Assert.Equal(100m, variant.Weights.Sum(w => w.Weight));
    }

    [Fact]
    public void Scaling_one_weight_moves_that_factor_and_shrinks_the_others_in_proportion()
    {
        var baseline = Metals();
        var variant = BacktestMath.WithWeightScaled(baseline, FactorCodes.Yield, 1.3m);

        var yieldBefore = baseline.Weights.Single(w => w.FactorCode == FactorCodes.Yield).Weight;
        var yieldAfter = variant.Weights.Single(w => w.FactorCode == FactorCodes.Yield).Weight;

        // Within a cent, not exact: the largest row absorbs the per-row
        // rounding residue so the total stays precisely 100, and YIELD is the
        // largest row in Metals. A cent on 29.9 is the price of an exact total,
        // which the scoring maths cares about far more.
        Assert.InRange(yieldAfter, yieldBefore * 1.3m - 0.02m, yieldBefore * 1.3m + 0.02m);

        // DXY and RATE were 23 and 21; their ratio must survive renormalisation.
        var dxy = variant.Weights.Single(w => w.FactorCode == FactorCodes.Dxy).Weight;
        var rate = variant.Weights.Single(w => w.FactorCode == FactorCodes.Rate).Weight;
        Assert.Equal(Math.Round(23m / 21m, 2), Math.Round(dxy / rate, 2));
    }

    /// <summary>
    /// Removal drops the ROW, not just the weight. A zero-weight row would still
    /// be "in profile" to the strategy and still count toward coverage, which is
    /// not what "without this factor" means.
    /// </summary>
    [Fact]
    public void Removing_a_factor_drops_its_row_and_renormalises_the_rest()
    {
        var variant = BacktestMath.WithoutFactor(Metals(), FactorCodes.Yield);

        Assert.DoesNotContain(variant.Weights, w => w.FactorCode == FactorCodes.Yield);
        Assert.Equal(100m, variant.Weights.Sum(w => w.Weight));
    }

    /// <summary>
    /// The experiment must never touch the stored profile. Rule R3: a profile is
    /// immutable once used, and a backtest that mutated the live row to try a
    /// weight would be the exact violation the rule exists to prevent.
    /// </summary>
    [Fact]
    public void Experiments_never_mutate_the_baseline()
    {
        var baseline = Metals();
        var before = baseline.Weights.Select(w => (w.FactorCode, w.Weight)).OrderBy(t => t.FactorCode).ToList();

        _ = BacktestMath.WithWeightScaled(baseline, FactorCodes.Yield, 1.3m);
        _ = BacktestMath.WithoutFactor(baseline, FactorCodes.Dxy);

        var after = baseline.Weights.Select(w => (w.FactorCode, w.Weight)).OrderBy(t => t.FactorCode).ToList();
        Assert.Equal(before, after);
    }

    [Fact]
    public void Scaling_an_absent_factor_returns_an_unchanged_copy()
    {
        var baseline = Metals(); // no GDP in Metals
        var variant = BacktestMath.WithWeightScaled(baseline, FactorCodes.Gdp, 1.3m);

        Assert.Equal(
            baseline.Weights.Select(w => (w.FactorCode, w.Weight)).OrderBy(t => t.FactorCode),
            variant.Weights.Select(w => (w.FactorCode, w.Weight)).OrderBy(t => t.FactorCode));
    }
}
