using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Scorecard.Api.Domain;
using Xunit;

namespace Scorecard.Api.Tests.Identity;

/// <summary>
/// The quiet failure this guards against: sign-in succeeds, a token comes back,
/// and every admin call still answers 403 because the token carries no role.
///
/// It happens when the claims factory is registered without the role type — the
/// container resolves the two-parameter factory only if AddRoles ran, and the
/// difference is invisible until an authorized request is made. Asserted here
/// because the alternative is finding out with a live credential in hand.
/// </summary>
public class RoleClaimWiringTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public void The_claims_factory_knows_about_roles()
    {
        using var scope = factory.Services.CreateScope();

        var claimsFactory = scope.ServiceProvider
            .GetRequiredService<IUserClaimsPrincipalFactory<AppUser>>();

        Assert.IsType<UserClaimsPrincipalFactory<AppUser, AppRole>>(claimsFactory);
    }

    /// <summary>
    /// RequireRole reads whichever claim type IdentityOptions names. If the two
    /// ever disagree the role is present in the principal and still ignored.
    /// </summary>
    [Fact]
    public void The_role_claim_type_is_the_one_authorization_reads()
    {
        using var scope = factory.Services.CreateScope();

        var options = scope.ServiceProvider.GetRequiredService<IOptions<IdentityOptions>>().Value;

        Assert.Equal(
            System.Security.Claims.ClaimTypes.Role,
            options.ClaimsIdentity.RoleClaimType);
    }

    [Fact]
    public void The_role_store_is_registered()
    {
        using var scope = factory.Services.CreateScope();

        var roles = scope.ServiceProvider.GetService<RoleManager<AppRole>>();

        Assert.NotNull(roles);
    }
}
