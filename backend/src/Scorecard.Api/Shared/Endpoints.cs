using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing.Patterns;

namespace Scorecard.Api.Shared;

public static class AuthPolicies
{
    /// <summary>Ingestion and scoring operations. Not a product tier.</summary>
    public const string Admin = "admin";
}

/// <summary>
/// Implemented by every vertical slice. Endpoints are discovered by assembly
/// scan, so adding a feature never means touching Program.cs — which is what
/// keeps the slicing honest as the surface grows.
/// </summary>
public interface IEndpoint
{
    void Map(IEndpointRouteBuilder app);
}

public static class EndpointExtensions
{
    /// <summary>
    /// Every route beneath this prefix requires the admin policy. Enforced by
    /// convention below rather than by a RequireAuthorization call on each
    /// endpoint, because the failure mode of the per-endpoint approach is an
    /// unprotected endpoint that looks exactly like a protected one.
    /// </summary>
    public const string AdminPrefix = "/api/v1/admin";

    public static IEndpointRouteBuilder MapFeatureEndpoints(this IEndpointRouteBuilder app)
    {
        // A group so one convention can see every feature endpoint. The empty
        // prefix leaves the routes themselves unchanged.
        var group = app.MapGroup(string.Empty);

        // Add is an explicit interface implementation on RouteGroupBuilder.
        ((IEndpointConventionBuilder)group).Add(endpoint =>
        {
            if (endpoint is RouteEndpointBuilder route && IsAdminRoute(route.RoutePattern))
            {
                endpoint.Metadata.Add(new AuthorizeAttribute(AuthPolicies.Admin));
            }
        });

        var endpoints = Assembly.GetExecutingAssembly()
            .GetTypes()
            .Where(t => t is { IsAbstract: false, IsInterface: false } && typeof(IEndpoint).IsAssignableFrom(t))
            .Select(Activator.CreateInstance)
            .Cast<IEndpoint>();

        foreach (var endpoint in endpoints) endpoint.Map(group);
        return app;
    }

    public static bool IsAdminRoute(RoutePattern pattern) =>
        IsAdminRoute(pattern.RawText);

    /// <summary>
    /// A raw string prefix is not enough: "/api/v1/administrators" starts with
    /// "/api/v1/admin" while being an entirely different resource. The prefix
    /// must end at a segment boundary.
    /// </summary>
    public static bool IsAdminRoute(string? rawRoute)
    {
        if (rawRoute is null) return false;

        var route = "/" + rawRoute.TrimStart('/');
        if (!route.StartsWith(AdminPrefix, StringComparison.OrdinalIgnoreCase)) return false;

        return route.Length == AdminPrefix.Length || route[AdminPrefix.Length] == '/';
    }
}
