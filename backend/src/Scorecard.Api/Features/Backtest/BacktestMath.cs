using Scorecard.Api.Domain;

namespace Scorecard.Api.Features.Backtest;

/// <summary>
/// One month-end observation: what the engine said, and what the market then did.
/// </summary>
public sealed record BacktestPoint(
    string Symbol,
    DateOnly AsOf,
    decimal Score,
    decimal Coverage,
    /// <summary>Next month's close over this month's close, minus one. Null when either close is missing.</summary>
    decimal? ForwardReturn);

/// <summary>
/// How often the score's side of neutral matched the next month's direction.
/// </summary>
public sealed record HitRate(
    int Observations,
    int Hits,
    /// <summary>Hits / Observations. Null below the minimum sample.</summary>
    decimal? Rate,
    /// <summary>
    /// Spearman rank correlation between score and forward return — the
    /// information coefficient. Null below the minimum sample.
    /// </summary>
    decimal? Ic);

/// <summary>
/// Pure arithmetic for the backtest. Kept out of the runner so the definitions
/// of "hit" and "IC" are testable on hand-written points and cannot drift
/// between a live run and a unit test.
/// </summary>
public static class BacktestMath
{
    /// <summary>
    /// Fewer than this and a hit rate is an anecdote. Thirty is the conventional
    /// floor for a proportion to have a usable standard error (~9pp here).
    /// </summary>
    public const int MinimumObservations = 30;

    /// <summary>
    /// Scores this close to neutral are excluded from the hit rate. A 50.4
    /// carries no directional claim, and counting it as "bullish" would judge
    /// the model on calls it never made. Applied symmetrically.
    /// </summary>
    public const decimal NeutralBand = 2.5m;

    /// <summary>Simple return; the sign is all the hit rate reads.</summary>
    public static decimal? ForwardReturn(decimal? thisClose, decimal? nextClose)
    {
        if (thisClose is not { } a || nextClose is not { } b || a == 0m) return null;
        return b / a - 1m;
    }

    /// <summary>
    /// A hit is: score above neutral and the next month rose, or below and it
    /// fell. Flat months (exactly zero return) count against — the model made a
    /// directional claim and the market did not move.
    /// </summary>
    public static bool IsHit(decimal score, decimal forwardReturn) =>
        score > 50m ? forwardReturn > 0m : forwardReturn < 0m;

    public static HitRate Evaluate(IEnumerable<BacktestPoint> points)
    {
        var usable = points
            .Where(p => p.ForwardReturn is not null)
            .Where(p => Math.Abs(p.Score - 50m) > NeutralBand)
            .ToList();

        var hits = usable.Count(p => IsHit(p.Score, p.ForwardReturn!.Value));

        if (usable.Count < MinimumObservations)
            return new HitRate(usable.Count, hits, null, null);

        return new HitRate(
            usable.Count,
            hits,
            Math.Round((decimal)hits / usable.Count, 4),
            Spearman(
                usable.Select(p => p.Score).ToList(),
                usable.Select(p => p.ForwardReturn!.Value).ToList()));
    }

    /// <summary>
    /// Spearman rho: Pearson on the ranks. Ranks rather than raw values because
    /// the score is bounded and the returns are fat-tailed — one 12% month would
    /// otherwise dominate a Pearson coefficient over sixty ordinary ones.
    /// </summary>
    public static decimal? Spearman(IReadOnlyList<decimal> xs, IReadOnlyList<decimal> ys)
    {
        if (xs.Count != ys.Count || xs.Count < 3) return null;

        var rx = Ranks(xs);
        var ry = Ranks(ys);

        var mx = rx.Average();
        var my = ry.Average();

        double cov = 0, vx = 0, vy = 0;
        for (var i = 0; i < rx.Length; i++)
        {
            var dx = rx[i] - mx;
            var dy = ry[i] - my;
            cov += dx * dy;
            vx += dx * dx;
            vy += dy * dy;
        }

        if (vx == 0 || vy == 0) return null;
        return Math.Round((decimal)(cov / Math.Sqrt(vx * vy)), 4);
    }

    /// <summary>Average ranks for ties, so a run of identical scores does not fake a trend.</summary>
    private static double[] Ranks(IReadOnlyList<decimal> values)
    {
        var indexed = values.Select((v, i) => (v, i)).OrderBy(t => t.v).ToList();
        var ranks = new double[values.Count];

        var pos = 0;
        while (pos < indexed.Count)
        {
            var end = pos;
            while (end + 1 < indexed.Count && indexed[end + 1].v == indexed[pos].v) end++;

            // 1-based ranks, averaged across the tie run.
            var avg = (pos + 1 + end + 1) / 2.0;
            for (var k = pos; k <= end; k++) ranks[indexed[k].i] = avg;

            pos = end + 1;
        }

        return ranks;
    }

    /// <summary>
    /// A profile with ONE factor's weight scaled and the rest renormalised so the
    /// total stays 100. The shape every weight experiment takes: change one
    /// thing, hold the others in proportion, measure.
    ///
    /// Returns a detached copy — never the stored profile. Rule R3 says a profile
    /// is immutable once used, and a backtest that mutated the live row to try a
    /// weight would be the exact violation the rule exists to prevent.
    /// </summary>
    public static ScoringProfile WithWeightScaled(ScoringProfile baseline, string factorCode, decimal factor)
    {
        var weights = baseline.Weights.Where(w => w.IsEnabled).ToList();
        var target = weights.FirstOrDefault(w => w.FactorCode == factorCode);
        if (target is null) return Clone(baseline, weights.Select(w => (w.FactorCode, w.Weight, w.Polarity)));

        var scaledTarget = target.Weight * factor;
        var othersTotal = weights.Where(w => w != target).Sum(w => w.Weight);
        var remaining = 100m - scaledTarget;

        var rows = weights.Select(w => w == target
            ? (w.FactorCode, scaledTarget, w.Polarity)
            : (w.FactorCode, othersTotal == 0m ? 0m : w.Weight / othersTotal * remaining, w.Polarity));

        return Clone(baseline, rows);
    }

    /// <summary>A profile with one factor removed and the rest renormalised to 100.</summary>
    public static ScoringProfile WithoutFactor(ScoringProfile baseline, string factorCode) =>
        WithWeightScaled(baseline, factorCode, 0m);

    private static ScoringProfile Clone(
        ScoringProfile baseline, IEnumerable<(string Code, decimal Weight, short Polarity)> rows)
    {
        var clone = new ScoringProfile
        {
            Id = baseline.Id,
            Name = baseline.Name,
            Market = baseline.Market,
            Version = baseline.Version,
            IsActive = baseline.IsActive,
            BullishThreshold = baseline.BullishThreshold,
            BearishThreshold = baseline.BearishThreshold,
            MinCoverage = baseline.MinCoverage,
            CreatedAt = baseline.CreatedAt,
            Description = baseline.Description
        };

        // A zero-weight row is dropped rather than kept: the strategy treats
        // "no row" as "factor not in profile", which is the semantics a removal
        // experiment needs. A 0-weight row would still occupy a column and
        // still count toward coverage.
        var kept = rows.Where(r => r.Weight > 0m)
            .Select(r => (r.Code, Weight: Math.Round(r.Weight, 2), r.Polarity))
            .ToList();

        // Per-row rounding leaves a residue (99.99 or 100.01). It is not
        // cosmetic: maxAbs is the sum of participating weights, so a profile
        // that totals 99.99 rescales every contribution by a hair against the
        // baseline it is being compared to. Absorbed into the largest row, where
        // a cent is smallest in proportion.
        if (kept.Count > 0)
        {
            var residue = 100m - kept.Sum(r => r.Weight);
            var largest = kept.IndexOf(kept.MaxBy(r => r.Weight));
            kept[largest] = (kept[largest].Code, kept[largest].Weight + residue, kept[largest].Polarity);
        }

        foreach (var (code, weight, polarity) in kept)
        {
            clone.Weights.Add(new ProfileWeight
            {
                Id = Guid.NewGuid(),
                ProfileId = clone.Id,
                FactorCode = code,
                Weight = weight,
                Polarity = polarity,
                IsEnabled = true
            });
        }

        return clone;
    }
}
