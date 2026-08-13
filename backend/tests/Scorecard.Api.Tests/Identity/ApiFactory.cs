using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace Scorecard.Api.Tests.Identity;

/// <summary>
/// Boots the real application — the real endpoint table, the real authorization
/// wiring — without touching Postgres.
///
/// Migration and seeding are the only startup paths that open a connection, and
/// both are switched off here, so these tests assert on how the app is
/// CONFIGURED rather than on what a database contains. That is exactly the layer
/// where an unprotected admin route would hide.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    protected override IHost CreateHost(IHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureHostConfiguration(config => config.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["Database:MigrateOnStartup"] = "false",
                ["Scheduler:Enabled"] = "false",
                // No admin account, so the seeder has nothing to write even if it ran.
                ["Admin:Email"] = null,
                ["Admin:Password"] = null
            }));

        return base.CreateHost(builder);
    }
}
