using Microsoft.AspNetCore.Identity;
using Scorecard.Api.Domain;
using Scorecard.Api.Infrastructure.Identity;
using Scorecard.Api.Shared;

namespace Scorecard.Api.Features.Identity;

public sealed record CurrentUserDto(
    Guid Id,
    string Email,
    string TimeZoneId,
    string PreferredLocale,
    IReadOnlyList<string> Roles,
    /// <summary>
    /// Derived here rather than left to the client to infer from
    /// <see cref="Roles"/>. The UI needs one boolean to decide what to render,
    /// and a client that string-matches a role name is a client that will
    /// eventually match the wrong one.
    /// </summary>
    bool IsAdmin);

/// <summary>
/// Who am I. Identity's own endpoints cover sign-in and tokens but not this:
/// its bearer tokens are opaque, so a caller cannot read a role out of one.
///
/// Authorization still lives on the endpoints themselves. This exists so the UI
/// can avoid OFFERING an action the caller cannot take — hiding a button is a
/// courtesy, never a control.
/// </summary>
public sealed class GetCurrentUserEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapGet("/api/v1/me", async (
                ICurrentUser current,
                UserManager<AppUser> users,
                CancellationToken ct) =>
            {
                var user = await users.FindByIdAsync(current.RequiredUserId.ToString());
                if (user is null) return Results.NotFound();

                var roles = await users.GetRolesAsync(user);

                return Results.Ok(new CurrentUserDto(
                    user.Id,
                    user.Email ?? string.Empty,
                    user.TimeZoneId,
                    user.PreferredLocale,
                    roles.ToArray(),
                    roles.Contains(AppRoles.Admin)));
            })
            .RequireAuthorization()
            .WithName("GetCurrentUser")
            .WithTags("Auth")
            .Produces<CurrentUserDto>();
}
