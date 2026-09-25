using Scorecard.Api.Domain;
using Scorecard.Api.Infrastructure.Database.Seed;
using Scorecard.Api.Scoring;
using Scorecard.Api.Scoring.Contributors;

namespace Scorecard.Api.Tests.Scoring;

/// <summary>
/// No database, no host, no clock. The engine is exercised through exactly the
/// same projection the API uses, which is only possible because contributors are
/// pure functions of a ScoringContext (rule R1).
/// </summary>
internal static class Fixture
{
    public static readonly DateTimeOffset AsOf = new(2026, 8, 3, 0, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// Scanned, not listed — the same assembly sweep Program.cs performs.
    ///
    /// This was a hand-written list, and adding CLAIMS in profile v7 showed why
    /// that is a trap: production picked the new contributor up automatically
    /// while every test kept scoring without it, so the factor read
    /// "unavailable" in nine assertions and the only symptom was a coverage
    /// figure a few points below the profile's own weights. A list that must be
    /// kept in sync by hand tests a different engine than the one that ships.
    /// </summary>
    public static IEnumerable<IScoreContributor> Contributors() =>
        typeof(FactorContributorBase).Assembly.GetTypes()
            .Where(t => t is { IsAbstract: false, IsInterface: false }
                        && typeof(IScoreContributor).IsAssignableFrom(t))
            .Select(t => (IScoreContributor)Activator.CreateInstance(t)!)
            .ToList();

    public static ScoringDataSet Data(DateTimeOffset? asOf = null)
    {
        var at = asOf ?? AsOf;
        var bundle = SeedData.Build(at);
        return ScoringDataLoader.Project(
            bundle.Factors, bundle.Assets, bundle.Profiles, bundle.Indicators,
            bundle.Releases, bundle.Series, bundle.Observations,
            SeedData.CurrencyPolicies(), at);
    }

    /// <summary>
    /// Data is always seeded at <see cref="AsOf"/>; only the evaluation instant
    /// moves. Re-seeding at a later date would regenerate fresh releases and make
    /// the staleness rules untestable.
    /// </summary>
    public static ScoreResult Score(string symbol, DateTimeOffset? evaluateAt = null)
    {
        var data = Data(AsOf);
        var asset = data.Assets.Single(a => a.Symbol == symbol);
        var profile = data.Profiles[asset.Market];
        var context = ScoringDataLoader.BuildContext(data, asset, profile, evaluateAt ?? AsOf);
        return new MacroScoringStrategy(Contributors()).Score(context);
    }

    public static IEnumerable<(string Symbol, ScoreResult Result)> ScoreAll(DateTimeOffset? evaluateAt = null)
    {
        var data = Data(AsOf);
        var at = evaluateAt ?? AsOf;
        var strategy = new MacroScoringStrategy(Contributors());

        foreach (var asset in data.Assets)
        {
            var profile = data.Profiles[asset.Market];
            yield return (asset.Symbol, strategy.Score(ScoringDataLoader.BuildContext(data, asset, profile, at)));
        }
    }
}
