using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Scorecard.Api.Features.Backtest;
using Scorecard.Api.Features.Ingestion;
using Xunit;

namespace Scorecard.Api.Tests.Backtest;

/// <summary>
/// Runs the backtest against the LOCAL development database and writes the
/// result to disk. Not a unit test — an operator tool wearing xUnit as a
/// runner, because the admin endpoint is (correctly) behind a role and the
/// harness must not bypass that.
///
/// Skipped unless BACKTEST_OUT is set, so the ordinary suite never touches
/// Postgres or the network.
/// </summary>
public sealed class LiveBacktestHarness
{
    private static string? Out => Environment.GetEnvironmentVariable("BACKTEST_OUT");

    private sealed class DevFactory : WebApplicationFactory<Program>
    {
        protected override IHost CreateHost(IHostBuilder builder)
        {
            // Development, not Testing: that is what loads user-secrets (FRED
            // key) and the dev connection string. The scheduler is switched off
            // so a tick cannot run in the background while the replay reads.
            builder.UseEnvironment("Development");
            builder.ConfigureHostConfiguration(config => config.AddInMemoryCollection(
                new Dictionary<string, string?> { ["Scheduler:Enabled"] = "false" }));
            return base.CreateHost(builder);
        }
    }

    /// <summary>
    /// One-off: pull the full FRED history for the two USD-scoped series, so the
    /// full-model layer of the backtest is not capped at the live two-year
    /// window. Idempotent — the sync upserts by date.
    /// </summary>
    [Fact]
    public async Task Deepen_series_history()
    {
        if (Out is null) return;

        using var factory = new DevFactory();
        using var scope = factory.Services.CreateScope();
        var sync = scope.ServiceProvider.GetRequiredService<SyncSeriesHandler>();

        var result = await sync.HandleAsync(null, new DateOnly(1996, 1, 1), CancellationToken.None);

        var report = string.Join("\n", result.Series.Select(s =>
            $"{s.Code}: fetched {s.Fetched}, inserted {s.Inserted}, updated {s.Updated}"));
        await File.WriteAllTextAsync(Path.Combine(Out, "deepen.txt"), report);
    }

    /// <summary>
    /// The calibration question: does distance from neutral predict the hit
    /// rate? Dumps every baseline point so the bucketing can happen offline.
    /// </summary>
    [Fact]
    public async Task Dump_points_for_calibration()
    {
        if (Out is null) return;

        using var factory = new DevFactory();
        using var scope = factory.Services.CreateScope();
        var handler = scope.ServiceProvider.GetRequiredService<RunBacktestHandler>();
        var json = new JsonSerializerOptions { WriteIndented = false };

        var macro = await handler.HandleAsync(
            new DateOnly(1999, 1, 1), new DateOnly(2026, 7, 31),
            ["RATE", "CPI", "LABOUR", "GDP", "DXY", "YIELD"],
            collectPoints: true, CancellationToken.None);
        await File.WriteAllTextAsync(
            Path.Combine(Out, "points_macro.json"), JsonSerializer.Serialize(macro, json));

        var full = await handler.HandleAsync(
            new DateOnly(2018, 6, 1), new DateOnly(2026, 7, 31),
            null, collectPoints: true, CancellationToken.None);
        await File.WriteAllTextAsync(
            Path.Combine(Out, "points_full.json"), JsonSerializer.Serialize(full, json));
    }

    [Fact]
    public async Task Run_two_layers()
    {
        if (Out is null) return;

        using var factory = new DevFactory();
        using var scope = factory.Services.CreateScope();
        var handler = scope.ServiceProvider.GetRequiredService<RunBacktestHandler>();
        var json = new JsonSerializerOptions { WriteIndented = true };

        // Layer 1 — the four macro factors over everything ECB-era forex has:
        // 1999 onward. COT/TREND/CLAIMS are excluded by name so the comparison is
        // about the macro weights alone, on ~320 months × 8 pairs.
        var macro = await handler.HandleAsync(
            new DateOnly(1999, 1, 1), new DateOnly(2026, 7, 31),
            ["RATE", "CPI", "LABOUR", "GDP", "DXY", "YIELD"],
            CancellationToken.None);
        await File.WriteAllTextAsync(
            Path.Combine(Out, "layer1_macro.json"), JsonSerializer.Serialize(macro, json));

        // Layer 2 — every factor, from the first month all nine have real data.
        var full = await handler.HandleAsync(
            new DateOnly(2018, 6, 1), new DateOnly(2026, 7, 31),
            null, CancellationToken.None);
        await File.WriteAllTextAsync(
            Path.Combine(Out, "layer2_full.json"), JsonSerializer.Serialize(full, json));
    }
}
