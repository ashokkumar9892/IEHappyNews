using IEHappyNews.Core;
using IEHappyNews.Core.Dtos;
using IEHappyNews.Core.Entities;
using IEHappyNews.Core.Utilities;
using IEHappyNews.Infrastructure.Data;
using IEHappyNews.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace IEHappyNews.Infrastructure.Provisioning;

public sealed class CountyDefinition
{
    public string Name { get; set; } = "";
    public List<string> Cities { get; set; } = [];
}

/// <summary>Everything needed to launch a new local newspaper website on the shared framework.</summary>
public sealed class SiteProvisionRequest
{
    public string SiteKey { get; set; } = "";
    public string WebsiteName { get; set; } = "";
    public string? MastheadText { get; set; }
    public string PrimaryDomain { get; set; } = "";
    public List<string> ExtraDomains { get; set; } = [];
    public string GeographicArea { get; set; } = "";
    public string State { get; set; } = "";
    public string TimeZone { get; set; } = "America/Los_Angeles";
    public string Tagline { get; set; } = "No Bad News. No Politics. No Paywalls.";
    public string Subtitle { get; set; } = "";
    public string ContactEmail { get; set; } = "";
    public List<CountyDefinition> Counties { get; set; } = [];
    public List<LinkDto> PromoLinks { get; set; } = [];
    public bool CreateHouseAds { get; set; } = true;
}

public class SiteProvisioner(AppDbContext db, TenantContext tenant, ILogger<SiteProvisioner> logger)
{
    public static readonly (string Name, bool Nav)[] DefaultCategories =
    [
        ("Community", true), ("Heartwarming", true), ("Local Heroes", false), ("Good Deeds", false), ("Education", false),
        ("Animals", false), ("Family", false), ("Humor", true), ("Inspirational", false), ("Local Events", false), ("Other", false)
    ];

    /// <summary>Creates a site with settings, domains, categories, counties/cities, house ads and an empty homepage layout.</summary>
    public async Task<int> ProvisionAsync(SiteProvisionRequest r)
    {
        var key = TextHelpers.Slugify(r.SiteKey);
        if (key.Length == 0) throw new AppValidationException("siteKey", "A site key is required.");
        if (string.IsNullOrWhiteSpace(r.WebsiteName)) throw new AppValidationException("websiteName", "A website name is required.");
        var primary = NormalizeHost(r.PrimaryDomain);
        if (primary.Length == 0) throw new AppValidationException("primaryDomain", "A primary domain is required.");
        var hosts = new[] { primary }.Concat(r.ExtraDomains.Select(NormalizeHost)).Where(h => h.Length > 0).Distinct().ToList();

        if (await db.Sites.AnyAsync(s => s.SiteKey == key)) throw new ConflictException($"A site with key '{key}' already exists.");
        var taken = await db.SiteDomains.Where(d => hosts.Contains(d.Hostname)).Select(d => d.Hostname).ToListAsync();
        if (taken.Count > 0) throw new ConflictException($"These domains are already assigned to another site: {string.Join(", ", taken)}");

        var now = DateTime.UtcNow;
        var site = new Site
        {
            Name = r.WebsiteName.Trim(),
            SiteKey = key,
            IsActive = true,
            Domains = hosts.Select(h => new SiteDomain { Hostname = h, IsPrimary = h == primary, CreatedDate = now }).ToList()
        };
        db.Sites.Add(site);
        await db.SaveChangesAsync();

        tenant.SetSite(site.SiteId, primary);
        var tz = SiteTimeService.Resolve(r.TimeZone);
        var area = r.GeographicArea.Trim();
        var name = r.WebsiteName.Trim();
        var email = string.IsNullOrWhiteSpace(r.ContactEmail) ? $"editor@{primary.Replace("www.", "")}" : r.ContactEmail.Trim();

        db.SiteSettings.Add(new SiteSettings
        {
            SiteId = site.SiteId,
            WebsiteName = name,
            DomainName = primary.Replace("www.", ""),
            MastheadText = string.IsNullOrWhiteSpace(r.MastheadText) ? name : r.MastheadText.Trim(),
            Tagline = r.Tagline,
            Subtitle = string.IsNullOrWhiteSpace(r.Subtitle) ? $"Bringing Good News to {area}" : r.Subtitle,
            GeographicArea = area,
            State = r.State,
            TimeZone = tz.Id,
            LaunchDate = TimeZoneInfo.ConvertTimeFromUtc(now, tz).Date,
            ContactEmail = email,
            AboutUsContent = DefaultContent.About(name, area),
            PrivacyPolicy = DefaultContent.Privacy(name, email),
            TermsAndConditions = DefaultContent.Terms(name),
            AdvertiseContent = DefaultContent.Advertise(name, area, email),
            FooterContent = $"{name} links to good news published by local newspapers, television stations, schools and community organizations. Every story belongs to its original publisher.",
            PromoLinksJson = PublicContentService.SerializeLinks(r.PromoLinks),
            SocialMediaLinksJson = "[]",
            SeoTitle = $"{name} — {r.Tagline}",
            SeoDescription = $"Uplifting, heartwarming and humorous local news from {area}. {r.Tagline}",
            SeoKeywords = $"good news, happy news, positive news, {area}, local news",
            ModifiedDate = now
        });

        foreach (var (c, i) in DefaultCategories.Select((c, i) => (c, i)))
            db.Categories.Add(new Category { Name = c.Name, Slug = TextHelpers.Slugify(c.Name), DisplayOrder = i, ShowInNavigation = c.Nav, IsActive = true });

        foreach (var (c, i) in r.Counties.Select((c, i) => (c, i)))
        {
            db.Counties.Add(new County
            {
                Name = c.Name,
                Slug = TextHelpers.Slugify(c.Name),
                DisplayOrder = i,
                IsActive = true,
                Cities = c.Cities.Distinct().OrderBy(x => x).Select(x => new City { Name = x, IsActive = true }).ToList()
            });
        }
        await db.SaveChangesAsync();

        if (r.CreateHouseAds)
        {
            var baseUrl = "https://" + primary.Replace("www.", "");
            db.Advertisements.AddRange(
                new Advertisement
                {
                    AdvertisementName = "House Ad — Submit a Story", AdvertiserName = name, Template = AdTemplate.Classic,
                    Headline = "Know Some Good News?", Subheadline = "Share It With Your Neighbors!",
                    BodyText = "Spotted a heartwarming story about your town? Send us the link and our editor will take a look.",
                    CallToAction = "Submit a Happy News Story", DisplayUrl = primary.Replace("www.", ""),
                    DestinationUrl = baseUrl + "/submit-story", ColumnSpan = 1, DisplayOrder = 90, IsActive = true
                },
                new Advertisement
                {
                    AdvertisementName = "House Ad — Advertise With Us", AdvertiserName = name, Template = AdTemplate.Coupon,
                    Headline = "Your Ad Could Be Here!", Subheadline = "Reach Thousands of Happy Readers",
                    BodyText = "Friendly rates for local businesses, clubs and community events.",
                    CallToAction = "Advertise With Us", DisplayUrl = primary.Replace("www.", "") + "/advertise",
                    DestinationUrl = baseUrl + "/advertise", ColumnSpan = 1, DisplayOrder = 95, IsActive = true
                });
            await db.SaveChangesAsync();
        }

        db.HomepageLayouts.Add(new HomepageLayout
        {
            Status = LayoutStatus.Published, ModifiedDate = now, PublishedDate = now, ModifiedBy = "provisioning",
            Sections = LayoutService.DefaultSkeleton().Select((s, i) => new HomepageLayoutSection { Position = i, SectionType = s.Type }).ToList()
        });
        await db.SaveChangesAsync();
        logger.LogInformation("Provisioned site {SiteKey} ({SiteId}) for {Domains}", key, site.SiteId, string.Join(", ", hosts));
        return site.SiteId;
    }

    public static string NormalizeHost(string? host)
    {
        var h = (host ?? "").Trim().ToLowerInvariant();
        if (h.Contains("://")) h = new Uri(h).Host;
        var colon = h.IndexOf(':');
        if (colon >= 0) h = h[..colon];
        return h.TrimEnd('.', '/');
    }

    public async Task AddDomainAsync(int siteId, string host)
    {
        var h = NormalizeHost(host);
        if (h.Length == 0 || await db.SiteDomains.AnyAsync(d => d.Hostname == h)) return;
        db.SiteDomains.Add(new SiteDomain { SiteId = siteId, Hostname = h, IsPrimary = false, CreatedDate = DateTime.UtcNow });
        await db.SaveChangesAsync();
    }
}

public static class DefaultContent
{
    public static string About(string name, string area) =>
$@"{name} is a free online newspaper devoted entirely to good news from {area}.

Every day our editor searches for uplifting, heartwarming, inspiring and humorous stories about the people, schools, businesses and organizations that make our communities special. We publish the headline, credit the original source, and link you directly to the full story.

Our promise is simple: No Bad News. No Politics. No Paywalls. You will never find crime reports, political arguments or subscription walls here — just the kind of news that makes you smile and feel proud of your neighbors.

We do not write or copy the articles we feature. Every story belongs to the newspaper, television station, school or organization that published it, and we encourage you to visit and support them.

Have you found a story that deserves a wider audience? Use the ""Submit a Happy News Story"" link and our editor will review it.";

    public static string Privacy(string name, string email) =>
$@"{name} respects your privacy. We do not sell, rent or share personal information.

We do not require accounts, and we do not use advertising trackers or third-party analytics services. To understand which stories readers enjoy, we count page views and clicks using an anonymous code that changes every day. We do not store your IP address in our reading statistics.

When you submit a story, we keep the link, any headline, comment, photograph or document you provide, and your name only if you choose to share it. Your name is displayed with a story only when you give permission.

Our website uses a small number of essential cookies only for editor sign-in. Visitors reading the newspaper do not receive tracking cookies.

Links on our website lead to other websites, which have their own privacy policies.

Questions about privacy may be sent to {email}.";

    public static string Terms(string name) =>
$@"By using {name} you agree to these terms.

{name} publishes headlines and short original summaries that link to articles published by other organizations. Those articles, including their text, photographs and trademarks, belong to their respective owners. We do not republish complete articles.

We make every effort to link only to accurate, appropriate and freely available stories, but we are not responsible for the content of other websites. If you believe a link is inaccurate or inappropriate, please contact us and we will review it promptly.

Story submissions are reviewed by our editor and may be edited, declined or published at our discretion. By submitting, you confirm that the information you provide is accurate to the best of your knowledge, and that any photograph or story you attach is your own work or that you have permission to share it.

Advertisements are provided by their advertisers. An advertisement does not imply endorsement.

These terms may be updated from time to time. Continued use of the website means you accept the current version.";

    public static string Advertise(string name, string area, string email) =>
$@"Put your business in front of thousands of happy readers across {area}.

{name} readers visit because they want to feel good about their community. That makes our pages an ideal, family-friendly place for local businesses, clubs, churches, schools and events.

Advertisements appear in classic newspaper style among the day's top stories, in single-column, double-column and full-width sizes. We can design your advertisement for you at no extra charge.

There are no long-term contracts. Rates are friendly to small businesses and community organizations.

To reserve space or ask questions, write to {email}.";
}
