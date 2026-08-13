using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Scorecard.Api.Shared;
using Xunit;

namespace Scorecard.Api.Tests.Identity;

/// <summary>
/// Six admin endpoints shipped unauthenticated through the whole macro phase.
/// That was defensible while every byte in the database was public; the journal
/// ends it. These tests read the endpoint table the application actually built,
/// so they fail on the endpoint someone forgets rather than on the one someone
/// remembered to list here.
/// </summary>
public class AdminAuthorizationTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private IEnumerable<RouteEndpoint> Routes() =>
        factory.Services.GetRequiredService<EndpointDataSource>()
            .Endpoints.OfType<RouteEndpoint>();

    [Fact]
    public void Every_admin_route_requires_authorization()
    {
        var unprotected = Routes()
            .Where(e => EndpointExtensions.IsAdminRoute(e.RoutePattern))
            .Where(e => e.Metadata.GetMetadata<IAuthorizeData>() is null)
            .Select(e => e.RoutePattern.RawText)
            .ToArray();

        Assert.Empty(unprotected);
    }

    /// <summary>
    /// Guards the guard: if the convention silently stopped matching, the test
    /// above would pass over an empty set and prove nothing.
    /// </summary>
    [Fact]
    public void The_admin_surface_is_not_empty()
    {
        var admin = Routes()
            .Where(e => EndpointExtensions.IsAdminRoute(e.RoutePattern))
            .ToArray();

        Assert.True(admin.Length >= 6, $"Expected the admin routes to still exist, found {admin.Length}.");
    }

    /// <summary>
    /// Macro data is public and stays public. An accidental blanket policy would
    /// break every anonymous read the product's marketing surface depends on.
    /// </summary>
    [Theory]
    [InlineData("/api/v1/top-setups")]
    [InlineData("/api/v1/heatmap")]
    [InlineData("/api/v1/market-snapshot")]
    [InlineData("/api/v1/assets")]
    [InlineData("/api/v1/calendar")]
    [InlineData("/api/v1/factors")]
    [InlineData("/health")]
    public void Public_routes_stay_anonymous(string route)
    {
        var endpoint = Routes().SingleOrDefault(e =>
            string.Equals("/" + e.RoutePattern.RawText?.TrimStart('/'), route, StringComparison.Ordinal));

        Assert.NotNull(endpoint);
        Assert.Null(endpoint!.Metadata.GetMetadata<IAuthorizeData>());
    }

    [Theory]
    [InlineData("/api/v1/admin/sync/run", true)]
    [InlineData("/api/v1/admin/releases", true)]
    [InlineData("api/v1/admin/scores/calculate", true)]
    [InlineData("/api/v1/administrators", false)]
    [InlineData("/api/v1/assets", false)]
    [InlineData(null, false)]
    public void Admin_prefix_matching_does_not_over_or_under_reach(string? route, bool expected) =>
        Assert.Equal(expected, EndpointExtensions.IsAdminRoute(route));
}
