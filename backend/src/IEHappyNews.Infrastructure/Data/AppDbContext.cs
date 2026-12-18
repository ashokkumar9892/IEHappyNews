using IEHappyNews.Core;
using IEHappyNews.Core.Entities;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace IEHappyNews.Infrastructure.Data;

/// <summary>
/// Application database. Every site-owned entity is filtered by the current site (tenant),
/// so one website can never read or modify another website's data through normal queries.
/// </summary>
/// <summary>
/// The database schema that holds this application's tables (setting Database:Schema; empty = dbo).
/// A separate schema lets the newspaper share a database with another application without its tables mixing with theirs.
/// </summary>
public sealed partial class DatabaseSchema
{
    public string? Name { get; }

    public DatabaseSchema(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return;
        name = name.Trim();
        if (!ValidName().IsMatch(name)) throw new InvalidOperationException("Database:Schema may contain only letters, digits and underscores, and must start with a letter.");
        Name = name;
    }

    [System.Text.RegularExpressions.GeneratedRegex("^[A-Za-z][A-Za-z0-9_]{0,62}$")]
    private static partial System.Text.RegularExpressions.Regex ValidName();
}

public class AppDbContext(DbContextOptions<AppDbContext> options, ITenantContext? tenant = null, DatabaseSchema? schema = null)
    : IdentityDbContext<ApplicationUser>(options)
{
    /// <summary>SiteId used by global query filters. 0 (matches nothing) when no site is resolved.</summary>
    public int CurrentSiteId => tenant?.SiteId ?? 0;

    public DbSet<Site> Sites => Set<Site>();
    public DbSet<SiteDomain> SiteDomains => Set<SiteDomain>();
    public DbSet<SiteSettings> SiteSettings => Set<SiteSettings>();
    public DbSet<UserSite> UserSites => Set<UserSite>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<County> Counties => Set<County>();
    public DbSet<City> Cities => Set<City>();
    public DbSet<NewsStory> NewsStories => Set<NewsStory>();
    public DbSet<PublishedUrlHistory> PublishedUrlHistory => Set<PublishedUrlHistory>();
    public DbSet<StorySubmission> StorySubmissions => Set<StorySubmission>();
    public DbSet<Advertisement> Advertisements => Set<Advertisement>();
    public DbSet<HomepageLayout> HomepageLayouts => Set<HomepageLayout>();
    public DbSet<HomepageLayoutSection> HomepageLayoutSections => Set<HomepageLayoutSection>();
    public DbSet<HomepageLayoutItem> HomepageLayoutItems => Set<HomepageLayoutItem>();
    public DbSet<PageView> PageViews => Set<PageView>();
    public DbSet<StoryClick> StoryClicks => Set<StoryClick>();
    public DbSet<AdvertisementClick> AdvertisementClicks => Set<AdvertisementClick>();
    public DbSet<AdvertisementImpression> AdvertisementImpressions => Set<AdvertisementImpression>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<MediaFile> MediaFiles => Set<MediaFile>();

    /// <summary>All DateTime values are stored as UTC and read back with DateTimeKind.Utc (serialized with a trailing Z).</summary>
    protected override void ConfigureConventions(ModelConfigurationBuilder builder)
    {
        builder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
        builder.Properties<DateTime?>().HaveConversion<NullableUtcDateTimeConverter>();
    }

    private sealed class UtcDateTimeConverter() : Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTime, DateTime>(
        v => v.Kind == DateTimeKind.Local ? v.ToUniversalTime() : v,
        v => DateTime.SpecifyKind(v, DateTimeKind.Utc));

    private sealed class NullableUtcDateTimeConverter() : Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTime?, DateTime?>(
        v => v.HasValue && v.Value.Kind == DateTimeKind.Local ? v.Value.ToUniversalTime() : v,
        v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v);

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);
        if (schema?.Name is { } schemaName) b.HasDefaultSchema(schemaName);

        b.Entity<ApplicationUser>(e =>
        {
            e.Property(x => x.DisplayName).HasMaxLength(100);
        });

        b.Entity<Site>(e =>
        {
            e.HasKey(x => x.SiteId);
            e.Property(x => x.Name).HasMaxLength(150).IsRequired();
            e.Property(x => x.SiteKey).HasMaxLength(60).IsRequired();
            e.HasIndex(x => x.SiteKey).IsUnique();
            e.HasOne(x => x.Settings).WithOne(x => x.Site).HasForeignKey<SiteSettings>(x => x.SiteId);
        });

        b.Entity<SiteDomain>(e =>
        {
            e.HasKey(x => x.SiteDomainId);
            e.Property(x => x.Hostname).HasMaxLength(253).IsRequired();
            e.HasIndex(x => x.Hostname).IsUnique();
            e.HasOne(x => x.Site).WithMany(x => x.Domains).HasForeignKey(x => x.SiteId);
        });

        b.Entity<SiteSettings>(e =>
        {
            e.HasKey(x => x.SiteId);
            e.Property(x => x.WebsiteName).HasMaxLength(150);
            e.Property(x => x.DomainName).HasMaxLength(253);
            e.Property(x => x.MastheadText).HasMaxLength(150);
            e.Property(x => x.LogoPath).HasMaxLength(500);
            e.Property(x => x.Tagline).HasMaxLength(200);
            e.Property(x => x.Subtitle).HasMaxLength(200);
            e.Property(x => x.GeographicArea).HasMaxLength(200);
            e.Property(x => x.State).HasMaxLength(60);
            e.Property(x => x.TimeZone).HasMaxLength(80);
            e.Property(x => x.TopBarRightText).HasMaxLength(80);
            e.Property(x => x.PrimaryColor).HasMaxLength(7);
            e.Property(x => x.SecondaryColor).HasMaxLength(7);
            e.Property(x => x.BackgroundColor).HasMaxLength(7);
            e.Property(x => x.MastheadFont).HasMaxLength(80);
            e.Property(x => x.BodyFont).HasMaxLength(80);
            e.Property(x => x.ContactEmail).HasMaxLength(254);
            e.Property(x => x.FooterContent).HasMaxLength(2000);
            e.Property(x => x.SeoTitle).HasMaxLength(200);
            e.Property(x => x.SeoDescription).HasMaxLength(400);
            e.Property(x => x.SeoKeywords).HasMaxLength(400);
            e.Property(x => x.OgImagePath).HasMaxLength(500);
            e.Property(x => x.ModifiedBy).HasMaxLength(256);
            e.HasQueryFilter(x => x.SiteId == CurrentSiteId);
        });

        b.Entity<UserSite>(e =>
        {
            e.HasKey(x => new { x.UserId, x.SiteId });
            e.Property(x => x.Role).HasMaxLength(20);
            e.HasOne(x => x.User).WithMany(x => x.Sites).HasForeignKey(x => x.UserId);
            e.HasOne(x => x.Site).WithMany().HasForeignKey(x => x.SiteId);
            e.HasQueryFilter(x => x.SiteId == CurrentSiteId);
        });

        b.Entity<Category>(e =>
        {
            e.HasKey(x => x.CategoryId);
            e.Property(x => x.Name).HasMaxLength(80).IsRequired();
            e.Property(x => x.Slug).HasMaxLength(80).IsRequired();
            e.HasIndex(x => new { x.SiteId, x.Slug }).IsUnique();
            e.HasOne<Site>().WithMany().HasForeignKey(x => x.SiteId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => x.SiteId == CurrentSiteId);
        });

        b.Entity<County>(e =>
        {
            e.HasKey(x => x.CountyId);
            e.Property(x => x.Name).HasMaxLength(100).IsRequired();
            e.Property(x => x.Slug).HasMaxLength(100).IsRequired();
            e.HasIndex(x => new { x.SiteId, x.Slug }).IsUnique();
            e.HasOne<Site>().WithMany().HasForeignKey(x => x.SiteId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => x.SiteId == CurrentSiteId);
        });

        b.Entity<City>(e =>
        {
            e.HasKey(x => x.CityId);
            e.Property(x => x.Name).HasMaxLength(100).IsRequired();
            e.HasIndex(x => new { x.SiteId, x.CountyId, x.Name }).IsUnique();
            e.HasOne(x => x.County).WithMany(x => x.Cities).HasForeignKey(x => x.CountyId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => x.SiteId == CurrentSiteId);
        });

        b.Entity<NewsStory>(e =>
        {
            e.HasKey(x => x.StoryId);
            e.Property(x => x.Headline).HasMaxLength(300).IsRequired();
            e.Property(x => x.OriginalArticleUrl).HasMaxLength(2000).IsRequired();
            e.Property(x => x.NormalizedUrl).HasMaxLength(800).IsRequired();
            e.Property(x => x.NewsSource).HasMaxLength(150).IsRequired();
            e.Property(x => x.ShortDescription).HasMaxLength(1000);
            e.Property(x => x.ImageUrl).HasMaxLength(1000);
            e.Property(x => x.ImageAltText).HasMaxLength(300);
            e.Property(x => x.SubmittedBy).HasMaxLength(100);
            e.Property(x => x.CreatedBy).HasMaxLength(256);
            e.Property(x => x.ModifiedBy).HasMaxLength(256);
            // Database-level guarantee: one live story per article URL per site (safe under concurrent requests).
            e.HasIndex(x => new { x.SiteId, x.NormalizedUrl }).IsUnique().HasFilter("[IsDeleted] = 0")
                .HasDatabaseName("UX_NewsStories_Site_NormalizedUrl_Live");
            e.HasIndex(x => new { x.SiteId, x.IsDeleted, x.IsArchived, x.IsPublished, x.PublishedDate });
            e.HasIndex(x => new { x.SiteId, x.CategoryId });
            e.HasIndex(x => new { x.SiteId, x.CountyId });
            e.HasOne(x => x.Category).WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.County).WithMany().HasForeignKey(x => x.CountyId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.City).WithMany().HasForeignKey(x => x.CityId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Site>().WithMany().HasForeignKey(x => x.SiteId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => x.SiteId == CurrentSiteId);
        });

        b.Entity<PublishedUrlHistory>(e =>
        {
            e.HasKey(x => x.PublishedUrlHistoryId);
            e.Property(x => x.NormalizedUrl).HasMaxLength(800).IsRequired();
            e.Property(x => x.OriginalUrl).HasMaxLength(2000).IsRequired();
            e.Property(x => x.Headline).HasMaxLength(300);
            e.HasIndex(x => new { x.SiteId, x.NormalizedUrl }).IsUnique();
            e.HasOne<Site>().WithMany().HasForeignKey(x => x.SiteId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => x.SiteId == CurrentSiteId);
        });

        b.Entity<StorySubmission>(e =>
        {
            e.HasKey(x => x.SubmissionId);
            e.Property(x => x.OriginalUrl).HasMaxLength(2000).IsRequired();
            e.Property(x => x.NormalizedUrl).HasMaxLength(800).IsRequired();
            e.Property(x => x.SuggestedHeadline).HasMaxLength(300);
            e.Property(x => x.EditedHeadline).HasMaxLength(300);
            e.Property(x => x.ContributorName).HasMaxLength(100);
            e.Property(x => x.Comments).HasMaxLength(2000);
            e.Property(x => x.AdminNotes).HasMaxLength(2000);
            e.Property(x => x.NewsSource).HasMaxLength(150);
            e.Property(x => x.ReviewedBy).HasMaxLength(256);
            e.Property(x => x.SubmitterHash).HasMaxLength(64);
            e.HasIndex(x => new { x.SiteId, x.Status, x.CreatedDate });
            e.HasIndex(x => new { x.SiteId, x.NormalizedUrl });
            e.HasIndex(x => new { x.SiteId, x.SubmitterHash, x.CreatedDate });
            e.HasOne<Site>().WithMany().HasForeignKey(x => x.SiteId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => x.SiteId == CurrentSiteId);
        });

        b.Entity<Advertisement>(e =>
        {
            e.HasKey(x => x.AdvertisementId);
            e.Property(x => x.AdvertisementName).HasMaxLength(150).IsRequired();
            e.Property(x => x.AdvertiserName).HasMaxLength(150).IsRequired();
            e.Property(x => x.ImagePath).HasMaxLength(500);
            e.Property(x => x.AlternativeText).HasMaxLength(300);
            e.Property(x => x.Headline).HasMaxLength(150);
            e.Property(x => x.Subheadline).HasMaxLength(200);
            e.Property(x => x.BodyText).HasMaxLength(600);
            e.Property(x => x.CallToAction).HasMaxLength(100);
            e.Property(x => x.DisplayUrl).HasMaxLength(100);
            e.Property(x => x.DestinationUrl).HasMaxLength(2000).IsRequired();
            e.Property(x => x.CreatedBy).HasMaxLength(256);
            e.Property(x => x.ModifiedBy).HasMaxLength(256);
            e.HasIndex(x => new { x.SiteId, x.IsDeleted, x.IsActive });
            e.HasOne<Site>().WithMany().HasForeignKey(x => x.SiteId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => x.SiteId == CurrentSiteId);
        });

        b.Entity<HomepageLayout>(e =>
        {
            e.HasKey(x => x.HomepageLayoutId);
            e.Property(x => x.ModifiedBy).HasMaxLength(256);
            e.Property(x => x.PublishedBy).HasMaxLength(256);
            e.HasIndex(x => new { x.SiteId, x.Status }).IsUnique();
            e.HasMany(x => x.Sections).WithOne().HasForeignKey(x => x.HomepageLayoutId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<Site>().WithMany().HasForeignKey(x => x.SiteId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => x.SiteId == CurrentSiteId);
        });

        b.Entity<HomepageLayoutSection>(e =>
        {
            e.HasKey(x => x.HomepageLayoutSectionId);
            e.HasIndex(x => new { x.HomepageLayoutId, x.Position }).IsUnique();
            e.HasMany(x => x.Items).WithOne().HasForeignKey(x => x.HomepageLayoutSectionId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<HomepageLayoutItem>(e =>
        {
            e.HasKey(x => x.HomepageLayoutItemId);
            e.HasIndex(x => new { x.HomepageLayoutSectionId, x.SlotIndex, x.Position }).IsUnique();
            e.HasIndex(x => x.StoryId);
            e.HasIndex(x => x.AdvertisementId);
            e.HasOne(x => x.Story).WithMany().HasForeignKey(x => x.StoryId).OnDelete(DeleteBehavior.NoAction);
            e.HasOne(x => x.Advertisement).WithMany().HasForeignKey(x => x.AdvertisementId).OnDelete(DeleteBehavior.NoAction);
            e.ToTable(t => t.HasCheckConstraint("CK_LayoutItem_Target",
                "([ItemType] = 1 AND [StoryId] IS NOT NULL AND [AdvertisementId] IS NULL) OR ([ItemType] = 2 AND [AdvertisementId] IS NOT NULL AND [StoryId] IS NULL)"));
        });

        ConfigureAnalytics<PageView>(b, "PageViews", e =>
        {
            e.Property(x => x.Path).HasMaxLength(400).IsRequired();
            e.Property(x => x.ReferrerHost).HasMaxLength(253);
            e.Property(x => x.DeviceType).HasMaxLength(20);
            e.HasIndex(x => new { x.SiteId, x.LocalDate }).IncludeProperties(x => new { x.VisitorHash, x.IsValid });
        });
        ConfigureAnalytics<StoryClick>(b, "StoryClicks", e =>
        {
            e.Property(x => x.ReferrerPath).HasMaxLength(400);
            e.HasIndex(x => new { x.SiteId, x.LocalDate }).IncludeProperties(x => new { x.StoryId, x.IsValid });
            e.HasIndex(x => new { x.SiteId, x.StoryId, x.VisitorHash, x.OccurredAt });
            e.HasOne<NewsStory>().WithMany().HasForeignKey(x => x.StoryId).OnDelete(DeleteBehavior.NoAction);
        });
        ConfigureAnalytics<AdvertisementClick>(b, "AdvertisementClicks", e =>
        {
            e.Property(x => x.ReferrerPath).HasMaxLength(400);
            e.HasIndex(x => new { x.SiteId, x.LocalDate }).IncludeProperties(x => new { x.AdvertisementId, x.IsValid });
            e.HasIndex(x => new { x.SiteId, x.AdvertisementId, x.VisitorHash, x.OccurredAt });
            e.HasOne<Advertisement>().WithMany().HasForeignKey(x => x.AdvertisementId).OnDelete(DeleteBehavior.NoAction);
        });
        ConfigureAnalytics<AdvertisementImpression>(b, "AdvertisementImpressions", e =>
        {
            e.Property(x => x.Path).HasMaxLength(400);
            e.HasIndex(x => new { x.SiteId, x.LocalDate }).IncludeProperties(x => new { x.AdvertisementId, x.IsValid });
            e.HasIndex(x => new { x.SiteId, x.AdvertisementId, x.VisitorHash, x.OccurredAt });
            e.HasOne<Advertisement>().WithMany().HasForeignKey(x => x.AdvertisementId).OnDelete(DeleteBehavior.NoAction);
        });

        b.Entity<AuditLog>(e =>
        {
            e.HasKey(x => x.AuditLogId);
            e.Property(x => x.UserId).HasMaxLength(450);
            e.Property(x => x.UserName).HasMaxLength(256);
            e.Property(x => x.Action).HasMaxLength(60).IsRequired();
            e.Property(x => x.EntityType).HasMaxLength(60).IsRequired();
            e.Property(x => x.EntityId).HasMaxLength(60);
            e.Property(x => x.Details).HasMaxLength(2000);
            e.HasIndex(x => new { x.SiteId, x.CreatedDate });
            e.HasQueryFilter(x => x.SiteId == CurrentSiteId);
        });

        b.Entity<MediaFile>(e =>
        {
            e.HasKey(x => x.MediaFileId);
            e.Property(x => x.StoredFileName).HasMaxLength(100).IsRequired();
            e.Property(x => x.OriginalFileName).HasMaxLength(260).IsRequired();
            e.Property(x => x.ContentType).HasMaxLength(50).IsRequired();
            e.Property(x => x.Purpose).HasMaxLength(40);
            e.Property(x => x.CreatedBy).HasMaxLength(256);
            e.HasIndex(x => x.StoredFileName).IsUnique();
            e.Ignore(x => x.PublicPath);
            e.HasOne<Site>().WithMany().HasForeignKey(x => x.SiteId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => x.SiteId == CurrentSiteId);
        });
    }

    private void ConfigureAnalytics<T>(ModelBuilder b, string table, Action<Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder<T>> configure)
        where T : AnalyticsEvent
    {
        b.Entity<T>(e =>
        {
            e.ToTable(table);
            e.HasKey(x => x.Id);
            e.Property(x => x.VisitorHash).HasMaxLength(64).IsRequired();
            e.HasOne<Site>().WithMany().HasForeignKey(x => x.SiteId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => x.SiteId == CurrentSiteId);
            configure(e);
        });
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ApplyRules();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        ApplyRules();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    /// <summary>Stamps timestamps and enforces tenant ownership on every write.</summary>
    private void ApplyRules()
    {
        var now = DateTime.UtcNow;
        foreach (var entry in ChangeTracker.Entries())
        {
            if (entry.Entity is ISiteOwned owned)
            {
                if (entry.State == EntityState.Added)
                {
                    if (owned.SiteId == 0)
                    {
                        if (CurrentSiteId == 0) throw new InvalidOperationException($"Cannot add {entry.Entity.GetType().Name} without a site.");
                        owned.SiteId = CurrentSiteId;
                    }
                    else if (CurrentSiteId != 0 && owned.SiteId != CurrentSiteId)
                    {
                        throw new ForbiddenException("Cross-site write blocked.");
                    }
                }
                else if (entry.State is EntityState.Modified or EntityState.Deleted && CurrentSiteId != 0 && owned.SiteId != CurrentSiteId)
                {
                    throw new ForbiddenException("Cross-site write blocked.");
                }
            }

            if (entry.Entity is IAuditable auditable)
            {
                if (entry.State == EntityState.Added)
                {
                    if (auditable.CreatedDate == default) auditable.CreatedDate = now;
                    auditable.ModifiedDate = now;
                }
                else if (entry.State == EntityState.Modified)
                {
                    auditable.ModifiedDate = now;
                }
            }
        }
    }
}

/// <summary>Used only by the EF Core tools (dotnet ef migrations ...).</summary>
public class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var cs = Environment.GetEnvironmentVariable("IEHN_DESIGN_CONNECTION")
                 ?? "Server=localhost;Database=IEHappyNews_Design;Trusted_Connection=True;TrustServerCertificate=True";
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(cs).Options;
        return new AppDbContext(options);
    }
}
