using IEHappyNews.Core;
using IEHappyNews.Core.Entities;
using IEHappyNews.Infrastructure.Data;
using IEHappyNews.Infrastructure.Provisioning;
using IEHappyNews.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace IEHappyNews.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config, string contentRoot)
    {
        var cs = config.GetConnectionString("DefaultConnection")
                 ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection is not configured.");
        services.AddSingleton(new DatabaseSchema(config["Database:Schema"]));
        services.AddDbContext<AppDbContext>(o => o.UseSqlServer(cs, sql => sql.CommandTimeout(60)));

        services.AddMemoryCache();
        services.AddScoped<TenantContext>();
        services.AddScoped<ITenantContext>(sp => sp.GetRequiredService<TenantContext>());

        var uploads = config["Storage:UploadsPath"];
        if (string.IsNullOrWhiteSpace(uploads)) uploads = Path.Combine(contentRoot, "App_Data", "uploads");
        else if (!Path.IsPathRooted(uploads)) uploads = Path.Combine(contentRoot, uploads);
        Directory.CreateDirectory(uploads);
        services.AddSingleton<IFileStorage>(new LocalFileStorage(uploads));

        services.AddSingleton<VisitorHasher>();
        services.AddSingleton<SetupTokenProvider>();
        services.AddScoped<SiteResolver>();
        services.AddScoped<SiteTimeService>();
        services.AddScoped<AuditService>();
        services.AddScoped<LayoutService>();
        services.AddScoped<StoryService>();
        services.AddScoped<AdvertisementService>();
        services.AddScoped<MediaService>();
        services.AddScoped<SubmissionService>();
        services.AddScoped<PublicContentService>();
        services.AddScoped<AnalyticsService>();
        services.AddScoped<SettingsService>();
        services.AddScoped<AuthService>();
        services.AddScoped<UserAdminService>();
        services.AddScoped<SiteProvisioner>();
        services.AddScoped<DbInitializer>();
        services.AddHostedService<AutoArchiveBackgroundService>();

        services.AddSingleton<IEmailSender, SmtpEmailSender>();
        services.AddSingleton<BackgroundEmailQueue>();
        services.AddHostedService<EmailBackgroundService>();
        services.AddScoped<SubmissionAlertService>();
        services.AddScoped<PasswordResetService>();
        return services;
    }
}

/// <summary>Maps an incoming hostname to a website using the approved SiteDomains table only.</summary>
public class SiteResolver(AppDbContext db, IMemoryCache cache)
{
    public async Task<int?> ResolveAsync(string? host)
    {
        var h = SiteProvisioner.NormalizeHost(host);
        if (h.Length == 0 || h.Length > 253) return null;
        return await cache.GetOrCreateAsync($"host:{h}", async e =>
        {
            e.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5);
            return await db.SiteDomains.AsNoTracking()
                .Where(d => d.Hostname == h && d.Site!.IsActive)
                .Select(d => (int?)d.SiteId).FirstOrDefaultAsync();
        });
    }
}

public class DbInitializer(AppDbContext db, TenantContext tenant, SiteProvisioner provisioner, SetupTokenProvider setupToken, DatabaseSchema schema, IConfiguration config, ILogger<DbInitializer> logger)
{
    public async Task InitializeAsync()
    {
        if (config.GetValue("Database:ApplyMigrationsOnStartup", true))
        {
            // Migrations are written for dbo. In a shared database they would touch the other application's tables.
            if (schema.Name != null)
                throw new InvalidOperationException("Database:Schema is set, so Database:ApplyMigrationsOnStartup must be false. Create the tables with database/move-to-shared-database.ps1.");
            logger.LogInformation("Applying database migrations...");
            await db.Database.MigrateAsync();
        }

        var extraDomains = config.GetSection("Seed:ExtraDomains").Get<string[]>() ?? [];
        var site = await db.Sites.FirstOrDefaultAsync(s => s.SiteKey == "iehappynews");
        if (site is null && !await db.Sites.AnyAsync())
        {
            logger.LogInformation("Creating the IE Happy News website...");
            var siteId = await provisioner.ProvisionAsync(IEHappyNewsSeed.Profile(extraDomains));
            tenant.SetSite(siteId, "iehappynews.com");
            db.Advertisements.AddRange(IEHappyNewsSeed.PromotionalAds());
            await db.SaveChangesAsync();
            site = await db.Sites.FirstAsync(s => s.SiteId == siteId);
        }
        if (site is null) return;

        tenant.SetSite(site.SiteId, "iehappynews.com");
        foreach (var d in extraDomains) await provisioner.AddDomainAsync(site.SiteId, d);

        if (config.GetValue("Seed:DemoContent", false))
        {
            await IEHappyNewsSeed.SeedDemoContentAsync(db);
        }

        var sitesWithoutAdmin = await db.Sites.Where(s => !db.UserSites.IgnoreQueryFilters().Any(u => u.SiteId == s.SiteId && u.Role == SiteRoles.Admin))
            .Select(s => s.SiteKey).ToListAsync();
        if (sitesWithoutAdmin.Count > 0)
        {
            if (setupToken.IsGenerated)
                logger.LogWarning("FIRST-TIME SETUP: sites without an administrator: {Sites}. Open /wire-room/setup and use setup token {SetupToken} (or configure Setup__Token).",
                    string.Join(", ", sitesWithoutAdmin), setupToken.Token);
            else
                logger.LogWarning("FIRST-TIME SETUP: sites without an administrator: {Sites}. Open /wire-room/setup and enter the configured setup token.", string.Join(", ", sitesWithoutAdmin));
        }
    }
}

/// <summary>Runs the optional automatic archiving for every site, every 30 minutes.</summary>
public class AutoArchiveBackgroundService(IServiceScopeFactory scopes, ILogger<AutoArchiveBackgroundService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try { await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken); }
        catch (OperationCanceledException) { return; }

        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(30));
        do
        {
            try
            {
                List<int> siteIds;
                using (var scope = scopes.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    siteIds = await db.Sites.Where(s => s.IsActive).Select(s => s.SiteId).ToListAsync(stoppingToken);
                }
                foreach (var siteId in siteIds)
                {
                    using var scope = scopes.CreateScope();
                    scope.ServiceProvider.GetRequiredService<TenantContext>().SetSite(siteId, "background");
                    var archived = await scope.ServiceProvider.GetRequiredService<StoryService>().AutoArchiveAsync();
                    if (archived > 0) logger.LogInformation("Auto-archived {Count} stories for site {SiteId}", archived, siteId);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Automatic archiving failed");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
