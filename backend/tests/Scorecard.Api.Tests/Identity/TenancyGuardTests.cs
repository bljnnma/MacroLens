using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;
using Scorecard.Api.Domain;
using Scorecard.Api.Infrastructure.Database;
using Xunit;

namespace Scorecard.Api.Tests.Identity;

/// <summary>
/// The invariant behind every private row the journal will hold: an entity that
/// belongs to a trader is never queryable without a tenant predicate.
///
/// Asserted against the model the application actually builds, not against a
/// list maintained by hand. Adding a journal table in P1 and forgetting the
/// filter turns this red — which is the whole point, because the alternative
/// failure mode is one trader reading another's history in production.
/// </summary>
public class TenancyGuardTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private IModel Model()
    {
        using var scope = factory.Services.CreateScope();
        return scope.ServiceProvider.GetRequiredService<AppDbContext>().Model;
    }

    [Fact]
    public void Every_user_owned_entity_in_the_model_has_a_query_filter()
    {
        var unfiltered = Model().GetEntityTypes()
            .Where(e => typeof(IUserOwned).IsAssignableFrom(e.ClrType))
#pragma warning disable EF9100 // GetQueryFilter is the EF 9 surface for this.
            .Where(e => e.GetQueryFilter() is null)
#pragma warning restore EF9100
            .Select(e => e.ClrType.Name)
            .ToArray();

        Assert.Empty(unfiltered);
    }

    /// <summary>
    /// The other half of the same mistake: an owned type that was written but
    /// never mapped. It would have no filter because it has no presence at all,
    /// and the test above would never see it.
    /// </summary>
    [Fact]
    public void Every_user_owned_type_in_the_assembly_is_mapped()
    {
        var mapped = Model().GetEntityTypes().Select(e => e.ClrType).ToHashSet();

        var missing = typeof(AppUser).Assembly.GetTypes()
            .Where(t => t is { IsAbstract: false, IsInterface: false })
            .Where(t => typeof(IUserOwned).IsAssignableFrom(t))
            .Where(t => !mapped.Contains(t))
            .Select(t => t.Name)
            .ToArray();

        Assert.Empty(missing);
    }

    /// <summary>
    /// Users themselves are not tenant-scoped rows — Identity manages them, and
    /// filtering the users table by the current user would break login. Stated
    /// as a test so a future "apply the filter everywhere" refactor cannot do it
    /// quietly.
    /// </summary>
    [Fact]
    public void The_users_table_is_not_tenant_filtered()
    {
        var users = Model().FindEntityType(typeof(AppUser));

        Assert.NotNull(users);
        Assert.False(typeof(IUserOwned).IsAssignableFrom(typeof(AppUser)));
#pragma warning disable EF9100
        Assert.Null(users!.GetQueryFilter());
#pragma warning restore EF9100
    }
}
