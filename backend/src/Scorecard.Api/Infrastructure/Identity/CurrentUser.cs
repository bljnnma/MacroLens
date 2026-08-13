using System.Security.Claims;

namespace Scorecard.Api.Infrastructure.Identity;

/// <summary>
/// Who the request belongs to. The same shape as <c>ILocaleContext</c>: one
/// scoped fact about the request, resolved once, injected where needed.
/// </summary>
public interface ICurrentUser
{
    /// <summary>Null when the caller is anonymous — the macro endpoints still are.</summary>
    Guid? UserId { get; }

    bool IsAuthenticated { get; }

    /// <summary>
    /// The id, or a throw. Used by anything under an authorized endpoint, where
    /// an absent user means the pipeline is misconfigured rather than that the
    /// caller is a guest.
    /// </summary>
    Guid RequiredUserId { get; }
}

public sealed class CurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public Guid? UserId
    {
        get
        {
            var value = accessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier);
            return Guid.TryParse(value, out var id) ? id : null;
        }
    }

    public bool IsAuthenticated => UserId is not null;

    public Guid RequiredUserId => UserId
        ?? throw new InvalidOperationException(
            "No authenticated user on this request. An endpoint reading user-owned "
            + "data must sit behind RequireAuthorization.");
}

/// <summary>
/// Fixed identity for tests and for the tenancy query filter's design-time
/// model build, where no HTTP request exists.
/// </summary>
public sealed class StaticCurrentUser(Guid? userId) : ICurrentUser
{
    public Guid? UserId { get; } = userId;
    public bool IsAuthenticated => UserId is not null;
    public Guid RequiredUserId => UserId ?? throw new InvalidOperationException("No user set.");
}
