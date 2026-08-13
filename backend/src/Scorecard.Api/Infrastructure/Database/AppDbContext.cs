using System.Reflection;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Scorecard.Api.Domain;
using Scorecard.Api.Infrastructure.Identity;

namespace Scorecard.Api.Infrastructure.Database;

/// <summary>
/// Injected straight into handlers — no repository layer. DbContext is already a
/// unit of work plus a repository, and the only thing another abstraction would
/// buy is swapping Postgres, which will not happen.
///
/// It also carries Identity. One context rather than two because the journal's
/// rows point at users with real foreign keys, and a second context would make
/// those relationships unenforceable at the database level.
/// </summary>
public class AppDbContext(DbContextOptions<AppDbContext> options, ICurrentUser currentUser)
    : IdentityDbContext<AppUser, AppRole, Guid>(options)
{
    public DbSet<Factor> Factors => Set<Factor>();
    public DbSet<Asset> Assets => Set<Asset>();
    public DbSet<AssetCurrencyExposure> AssetCurrencyExposures => Set<AssetCurrencyExposure>();
    public DbSet<Indicator> Indicators => Set<Indicator>();
    public DbSet<IndicatorSource> IndicatorSources => Set<IndicatorSource>();
    public DbSet<CurrencyPolicy> CurrencyPolicies => Set<CurrencyPolicy>();
    public DbSet<MarketSeries> MarketSeries => Set<MarketSeries>();
    public DbSet<IndicatorRelease> IndicatorReleases => Set<IndicatorRelease>();
    public DbSet<SeriesObservation> SeriesObservations => Set<SeriesObservation>();
    public DbSet<CotReport> CotReports => Set<CotReport>();
    public DbSet<ScoringProfile> ScoringProfiles => Set<ScoringProfile>();
    public DbSet<ProfileWeight> ProfileWeights => Set<ProfileWeight>();
    public DbSet<AssetScore> AssetScores => Set<AssetScore>();
    public DbSet<AssetFactorScore> AssetFactorScores => Set<AssetFactorScore>();
    public DbSet<SyncSchedule> SyncSchedules => Set<SyncSchedule>();

    /// <summary>
    /// The tenant the query filters compare against. A property rather than a
    /// captured local so EF re-reads it per query instead of baking the first
    /// request's user into a cached plan.
    ///
    /// Null for anonymous callers and for background work, and a null tenant
    /// matches no rows. That is the safe direction: a misconfigured pipeline
    /// returns nothing rather than everything.
    /// </summary>
    public Guid? TenantId => currentUser.UserId;

    private static readonly MethodInfo ApplyUserFilterMethod =
        typeof(AppDbContext).GetMethod(
            nameof(ApplyUserFilter), BindingFlags.Instance | BindingFlags.NonPublic)!;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        // Identity's defaults are asp_net_users and friends, which read as a
        // framework leaking into the schema. Everything else here is named after
        // the thing it stores.
        modelBuilder.Entity<AppUser>().ToTable("users");
        modelBuilder.Entity<AppRole>().ToTable("roles");
        modelBuilder.Entity<Microsoft.AspNetCore.Identity.IdentityUserRole<Guid>>().ToTable("user_roles");
        modelBuilder.Entity<Microsoft.AspNetCore.Identity.IdentityUserClaim<Guid>>().ToTable("user_claims");
        modelBuilder.Entity<Microsoft.AspNetCore.Identity.IdentityUserLogin<Guid>>().ToTable("user_logins");
        modelBuilder.Entity<Microsoft.AspNetCore.Identity.IdentityUserToken<Guid>>().ToTable("user_tokens");
        modelBuilder.Entity<Microsoft.AspNetCore.Identity.IdentityRoleClaim<Guid>>().ToTable("role_claims");

        // Tenancy by construction. Every IUserOwned type gets the same filter,
        // discovered from the model rather than listed, so a new journal table
        // cannot be added without one. TenancyGuardTests asserts the invariant
        // holds for the model that actually ships.
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            if (!typeof(IUserOwned).IsAssignableFrom(entityType.ClrType)) continue;

            ApplyUserFilterMethod
                .MakeGenericMethod(entityType.ClrType)
                .Invoke(this, [modelBuilder]);
        }
    }

    private void ApplyUserFilter<T>(ModelBuilder modelBuilder) where T : class, IUserOwned =>
        modelBuilder.Entity<T>().HasQueryFilter(row => row.UserId == TenantId);

    public override Task<int> SaveChangesAsync(CancellationToken ct = default)
    {
        StampOwner();
        return base.SaveChangesAsync(ct);
    }

    public override int SaveChanges()
    {
        StampOwner();
        return base.SaveChanges();
    }

    /// <summary>
    /// The owner comes from the authenticated request, never from the request
    /// body. Without this a client could post someone else's UserId and write
    /// into their journal — the write-side twin of a missing query filter.
    /// </summary>
    private void StampOwner()
    {
        var tenant = TenantId;
        if (tenant is null) return;

        foreach (var entry in ChangeTracker.Entries<IUserOwned>())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.UserId = tenant.Value;
            }
            else if (entry.State == EntityState.Modified)
            {
                // Reassigning a row to another user is never a legitimate edit.
                entry.Property(nameof(IUserOwned.UserId)).IsModified = false;
            }
        }
    }
}
