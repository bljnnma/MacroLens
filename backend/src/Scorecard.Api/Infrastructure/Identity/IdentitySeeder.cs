using Microsoft.AspNetCore.Identity;
using Scorecard.Api.Domain;

namespace Scorecard.Api.Infrastructure.Identity;

public sealed class AdminSeedOptions
{
    public const string SectionName = "Admin";

    public string? Email { get; set; }

    /// <summary>
    /// Read from user-secrets or the environment, never from a checked-in file,
    /// and never written to a log — the same handling the FRED key gets.
    /// </summary>
    public string? Password { get; set; }
}

/// <summary>
/// Creates the admin role, and the admin account if credentials were supplied.
///
/// No fallback credential exists on purpose. A default admin password in source
/// is a backdoor that outlives every intention to change it; if the
/// configuration is absent the role is created, no account holds it, and the
/// admin endpoints answer 401 to everyone. That is the correct posture for a
/// deployment nobody configured.
/// </summary>
public sealed class IdentitySeeder(
    RoleManager<AppRole> roles,
    UserManager<AppUser> users,
    AdminSeedOptions options,
    TimeProvider clock,
    ILogger<IdentitySeeder> logger)
{
    public async Task SeedAsync(CancellationToken ct = default)
    {
        if (!await roles.RoleExistsAsync(AppRoles.Admin))
        {
            await roles.CreateAsync(new AppRole(AppRoles.Admin));
            logger.LogInformation("Created the {Role} role.", AppRoles.Admin);
        }

        if (string.IsNullOrWhiteSpace(options.Email) || string.IsNullOrWhiteSpace(options.Password))
        {
            logger.LogWarning(
                "No admin credentials configured (Admin:Email / Admin:Password). "
                + "The admin endpoints are unreachable until an account holds the {Role} role.",
                AppRoles.Admin);
            return;
        }

        var existing = await users.FindByEmailAsync(options.Email);
        if (existing is not null)
        {
            // The password is deliberately not reconciled. Overwriting it on every
            // start would mean a rotated password silently reverts to whatever the
            // configuration last held.
            if (!await users.IsInRoleAsync(existing, AppRoles.Admin))
            {
                await users.AddToRoleAsync(existing, AppRoles.Admin);
                logger.LogInformation("Granted {Role} to the existing admin account.", AppRoles.Admin);
            }
            return;
        }

        var admin = new AppUser
        {
            UserName = options.Email,
            Email = options.Email,
            EmailConfirmed = true,
            CreatedAt = clock.GetUtcNow()
        };

        var created = await users.CreateAsync(admin, options.Password);
        if (!created.Succeeded)
        {
            // Codes only. The description can quote the password back.
            logger.LogError(
                "Could not create the admin account: {Errors}",
                string.Join(", ", created.Errors.Select(e => e.Code)));
            return;
        }

        await users.AddToRoleAsync(admin, AppRoles.Admin);
        logger.LogInformation("Created the admin account and granted {Role}.", AppRoles.Admin);
    }
}
