using Microsoft.AspNetCore.Identity;

namespace Scorecard.Api.Domain;

/// <summary>
/// Guid keys rather than Identity's default string, so user ids match the key
/// type every other entity already uses and a foreign key needs no conversion.
/// </summary>
public class AppUser : IdentityUser<Guid>
{
    /// <summary>
    /// The trader's own timezone, IANA form ("Asia/Ulaanbaatar").
    ///
    /// Stored from the first day because session analysis depends on it. A trade
    /// is recorded in UTC; deciding whether it happened during the London
    /// session needs a zone, and back-filling one later would silently rewrite
    /// every historical session claim. Cheap now, wrong answers later.
    /// </summary>
    public string TimeZoneId { get; set; } = "UTC";

    /// <summary>Interface language, matching the frontend's mn/en locales.</summary>
    public string PreferredLocale { get; set; } = "mn";

    public DateTimeOffset CreatedAt { get; set; }
}

public class AppRole : IdentityRole<Guid>
{
    public AppRole() { }
    public AppRole(string name) : base(name) { }
}

public static class AppRoles
{
    /// <summary>
    /// Ingestion and scoring operations. Not a product tier — the only holder is
    /// whoever runs the platform.
    /// </summary>
    public const string Admin = "admin";
}

/// <summary>
/// Marks a row as belonging to exactly one trader.
///
/// The interface is what makes tenancy enforceable rather than remembered: every
/// implementor gets a global query filter, and a test asserts that none is
/// missing. A journal has no equivalent of "public data" — one query without a
/// tenant predicate is a breach, so this cannot rest on reviewer attention.
/// </summary>
public interface IUserOwned
{
    Guid UserId { get; set; }
}
