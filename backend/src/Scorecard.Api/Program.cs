using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Scorecard.Api.Features.Assets;
using Scorecard.Api.Features.Calendar;
using Scorecard.Api.Features.Dashboard;
using Scorecard.Api.Features.Heatmap;
using Scorecard.Api.Features.Ingestion;
using Scorecard.Api.Features.Scores;
using Scorecard.Api.Features.TopSetups;
using Scorecard.Api.Infrastructure.Database;
using Scorecard.Api.Infrastructure.Database.ReadModel;
using Scorecard.Api.Infrastructure.Database.Seed;
using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.Identity;
using Scorecard.Api.Domain;
using Scorecard.Api.Infrastructure.Identity;
using Scorecard.Api.Infrastructure.Localization;
using Scorecard.Api.Infrastructure.Providers;
using Scorecard.Api.Infrastructure.Scheduling;
using Scorecard.Api.Scoring;
using Scorecard.Api.Shared;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Postgres")
    ?? "Host=localhost;Port=5432;Database=scorecard;Username=scorecard;Password=scorecard";

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(connectionString)
        // snake_case is Postgres-native and avoids quoted identifiers everywhere.
        .UseSnakeCaseNamingConvention());

builder.Services.AddSingleton(TimeProvider.System);

// ── Identity ────────────────────────────────────────────────────────────────
// The journal is per-trader private data, which is the first thing on this
// platform that needs an owner. Macro data stays anonymous; see docs/journal-module.md §3.
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, CurrentUser>();

builder.Services.AddIdentityApiEndpoints<AppUser>(options =>
{
    // Length over composition. Character-class rules mostly produce "Passw0rd!"
    // and measurably weaken real passwords, so the floor is length instead.
    options.Password.RequiredLength = 10;
    options.Password.RequireDigit = false;
    options.Password.RequireUppercase = false;
    options.Password.RequireLowercase = false;
    options.Password.RequireNonAlphanumeric = false;

    options.User.RequireUniqueEmail = true;

    // Stays false until mail delivery exists. Requiring a confirmation nobody
    // can receive would lock out every account created before then.
    options.SignIn.RequireConfirmedAccount = false;

    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
})
    .AddRoles<AppRole>()
    .AddEntityFrameworkStores<AppDbContext>();

builder.Services.AddTransient<IEmailSender<AppUser>, LoggingEmailSender>();

builder.Services.AddAuthorizationBuilder()
    .AddPolicy(AuthPolicies.Admin, policy => policy.RequireRole(AppRoles.Admin));

builder.Services.Configure<AdminSeedOptions>(
    builder.Configuration.GetSection(AdminSeedOptions.SectionName));
builder.Services.AddScoped(sp =>
    sp.GetRequiredService<IOptions<AdminSeedOptions>>().Value);
builder.Services.AddScoped<IdentitySeeder>();

// Contributors are discovered rather than listed, so adding one is a single
// file. The resolver keeps the seam for a future market that genuinely
// aggregates differently.
foreach (var type in Assembly.GetExecutingAssembly().GetTypes()
             .Where(t => t is { IsAbstract: false, IsInterface: false }
                         && typeof(IScoreContributor).IsAssignableFrom(t)))
{
    builder.Services.AddScoped(typeof(IScoreContributor), type);
}

builder.Services.AddScoped<IScoringStrategy, MacroScoringStrategy>();
builder.Services.AddScoped<IScoringStrategyResolver, ScoringStrategyResolver>();
builder.Services.AddScoped<ScoringDataLoader>();

builder.Services.AddScoped<LatestScoresQuery>();
builder.Services.AddScoped<ProvenanceQuery>();
builder.Services.AddScoped<GetTopSetupsHandler>();
builder.Services.AddScoped<GetHeatmapHandler>();
builder.Services.AddScoped<GetAssetHandler>();
builder.Services.AddScoped<ListAssetsHandler>();
builder.Services.AddScoped<GetCalendarHandler>();
builder.Services.AddScoped<GetMarketSnapshotHandler>();
builder.Services.AddScoped<CalculateScoresHandler>();
builder.Services.AddScoped<Scorecard.Api.Features.Backtest.RunBacktestHandler>();
builder.Services.AddScoped<IngestReleaseHandler>();
builder.Services.AddScoped<SyncSeriesHandler>();
builder.Services.AddScoped<SyncReleasesHandler>();
builder.Services.AddScoped<SyncCotReportsHandler>();
builder.Services.AddScoped<SyncRunner>();
builder.Services.AddScoped<GetSyncStatusHandler>();
builder.Services.AddScoped<Scorecard.Api.Features.Positioning.GetCotPositioningHandler>();
builder.Services.AddScoped<Scorecard.Api.Features.Positioning.GetCotDetailHandler>();
builder.Services.AddScoped<Scorecard.Api.Features.Positioning.GetTrendHandler>();
builder.Services.AddScoped<Scorecard.Api.Features.Positioning.GetSeasonalityHandler>();

// The worker is only a timer; SyncRunner holds the behaviour and is also what
// POST /admin/sync/run calls, so the manual path cannot drift from the scheduled
// one. Disable via Scheduler:Enabled where FRED must not be called.
builder.Services.Configure<SchedulerOptions>(builder.Configuration.GetSection(SchedulerOptions.SectionName));
builder.Services.AddHostedService<SyncWorker>();

builder.Services.Configure<FredOptions>(builder.Configuration.GetSection(FredOptions.SectionName));
builder.Services.Configure<BisOptions>(builder.Configuration.GetSection(BisOptions.SectionName));
builder.Services.Configure<EurostatOptions>(builder.Configuration.GetSection(EurostatOptions.SectionName));
builder.Services.Configure<OecdOptions>(builder.Configuration.GetSection(OecdOptions.SectionName));
builder.Services.Configure<CftcOptions>(builder.Configuration.GetSection(CftcOptions.SectionName));
builder.Services.Configure<EcbOptions>(builder.Configuration.GetSection(EcbOptions.SectionName));
builder.Services.Configure<AlphaVantageOptions>(builder.Configuration.GetSection(AlphaVantageOptions.SectionName));

builder.Services.AddHttpClient<FredClient>((sp, http) =>
{
    var fred = sp.GetRequiredService<IOptions<FredOptions>>().Value;
    http.BaseAddress = new Uri(fred.BaseUrl);
    http.Timeout = TimeSpan.FromSeconds(30);
});

// The SDMX providers are slower than FRED — the OECD in particular takes tens of
// seconds for a wide key — so they get a longer timeout rather than a retry that
// would double an already-slow call.
builder.Services.AddHttpClient<BisClient>((sp, http) =>
{
    http.BaseAddress = new Uri(sp.GetRequiredService<IOptions<BisOptions>>().Value.BaseUrl);
    http.Timeout = TimeSpan.FromSeconds(60);
});
builder.Services.AddHttpClient<EurostatClient>((sp, http) =>
{
    http.BaseAddress = new Uri(sp.GetRequiredService<IOptions<EurostatOptions>>().Value.BaseUrl);
    http.Timeout = TimeSpan.FromSeconds(60);
});
builder.Services.AddHttpClient<OecdClient>((sp, http) =>
{
    http.BaseAddress = new Uri(sp.GetRequiredService<IOptions<OecdOptions>>().Value.BaseUrl);
    http.Timeout = TimeSpan.FromSeconds(90);
});
builder.Services.AddHttpClient<CftcClient>((sp, http) =>
{
    http.BaseAddress = new Uri(sp.GetRequiredService<IOptions<CftcOptions>>().Value.BaseUrl);
    http.Timeout = TimeSpan.FromSeconds(60);
});
builder.Services.AddHttpClient<EcbClient>((sp, http) =>
{
    http.BaseAddress = new Uri(sp.GetRequiredService<IOptions<EcbOptions>>().Value.BaseUrl);
    http.Timeout = TimeSpan.FromSeconds(60);
});
builder.Services.AddHttpClient<AlphaVantageClient>((sp, http) =>
{
    http.BaseAddress = new Uri(sp.GetRequiredService<IOptions<AlphaVantageOptions>>().Value.BaseUrl);
    http.Timeout = TimeSpan.FromSeconds(45);
});

// Registered by interface as well as concrete type so the registry can resolve a
// mapping row's DataSource without a switch statement anywhere in the codebase.
builder.Services.AddScoped<IReleaseProvider>(sp => sp.GetRequiredService<FredClient>());
builder.Services.AddScoped<IReleaseProvider>(sp => sp.GetRequiredService<BisClient>());
builder.Services.AddScoped<IReleaseProvider>(sp => sp.GetRequiredService<EurostatClient>());
builder.Services.AddScoped<IReleaseProvider>(sp => sp.GetRequiredService<OecdClient>());
builder.Services.AddScoped<IReleaseProvider>(sp => sp.GetRequiredService<CftcClient>());
builder.Services.AddScoped<IReleaseProvider>(sp => sp.GetRequiredService<EcbClient>());
builder.Services.AddScoped<IReleaseProvider>(sp => sp.GetRequiredService<AlphaVantageClient>());
builder.Services.AddScoped<ReleaseProviderRegistry>();
builder.Services.AddScoped<DatabaseSeeder>();

// Registered explicitly rather than pulling in the assembly-scanning package
// for a single validator.
builder.Services.AddScoped<IValidator<IngestReleaseRequest>, IngestReleaseValidator>();

builder.Services.AddScoped<LocaleContext>();
builder.Services.AddScoped<ILocaleContext>(sp => sp.GetRequiredService<LocaleContext>());

// Enums serialize as camelCase strings ("metals", "dollarIndex", "bullish") so
// they land on the frontend's existing union types with no mapping layer.
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(
        new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)));

builder.Services.AddOpenApi();

// The prototype frontend runs on 3000. The generated OpenAPI document is what
// its TypeScript types should be produced from, rather than hand-written.
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy
    .WithOrigins("http://localhost:3000")
    .AllowAnyHeader()
    .AllowAnyMethod()
    .AllowCredentials()));

var app = builder.Build();

app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.UseMiddleware<LocaleMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapGet("/health", () => Results.Ok(new { status = "ok", engine = EngineVersion.Current }))
    .WithTags("Ops");

// Register, login, refresh, password reset. Mounted under the versioned prefix
// so it ages with the rest of the surface.
app.MapGroup("/api/v1/auth").MapIdentityApi<AppUser>().WithTags("Auth");

app.MapFeatureEndpoints();

if (app.Configuration.GetValue("Database:MigrateOnStartup", true))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();
    await scope.ServiceProvider.GetRequiredService<DatabaseSeeder>().SeedAsync();
    await scope.ServiceProvider.GetRequiredService<IdentitySeeder>().SeedAsync();
}

app.Run();

/// <summary>
/// Top-level statements generate an internal Program, which WebApplicationFactory
/// cannot use as a type argument. Declaring it partial and public is the
/// documented way to let the test host boot the real application rather than a
/// reconstruction of it.
/// </summary>
public partial class Program;
