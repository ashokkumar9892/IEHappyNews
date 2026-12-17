using System.Globalization;
using System.Security;
using System.Text;
using System.Text.Json;
using IEHappyNews.Core;
using IEHappyNews.Core.Dtos;
using IEHappyNews.Core.Entities;
using IEHappyNews.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace IEHappyNews.Infrastructure.Services;

public class PublicContentService(AppDbContext db, ITenantContext tenant, IMemoryCache cache, SiteTimeService time)
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    public static IReadOnlyList<LinkDto> ParseLinks(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try { return JsonSerializer.Deserialize<List<LinkDto>>(json, JsonOpts) ?? []; }
        catch (JsonException) { return []; }
    }

    public static string SerializeLinks(IEnumerable<LinkDto>? links) => JsonSerializer.Serialize(links ?? [], JsonOpts);

    public void InvalidateSite() => cache.Remove($"site:{tenant.SiteId}");

    private static string Roman(int n)
    {
        var map = new[] { (1000, "M"), (900, "CM"), (500, "D"), (400, "CD"), (100, "C"), (90, "XC"), (50, "L"), (40, "XL"), (10, "X"), (9, "IX"), (5, "V"), (4, "IV"), (1, "I") };
        var sb = new StringBuilder();
        foreach (var (v, s) in map) while (n >= v) { sb.Append(s); n -= v; }
        return sb.ToString();
    }

    public async Task<PublicSiteDto> GetSiteAsync()
    {
        var siteId = tenant.RequireSiteId();
        var cached = await cache.GetOrCreateAsync($"site:{siteId}", async e =>
        {
            e.AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(60);
            var s = await db.SiteSettings.AsNoTracking().FirstOrDefaultAsync() ?? throw new NotFoundException("This website is not configured.");
            var nav = await db.Categories.AsNoTracking().Where(c => c.IsActive && c.ShowInNavigation).OrderBy(c => c.DisplayOrder).Select(c => new NavItemDto(c.Name, c.Slug)).ToListAsync();
            var cats = await db.Categories.AsNoTracking().Where(c => c.IsActive).OrderBy(c => c.DisplayOrder).Select(c => new NavItemDto(c.Name, c.Slug)).ToListAsync();
            var counties = await db.Counties.AsNoTracking().Where(c => c.IsActive).OrderBy(c => c.DisplayOrder).Select(c => new NavItemDto(c.Name, c.Slug)).ToListAsync();
            var now = DateTime.UtcNow;
            var hasDemo = await db.NewsStories.AsNoTracking().Where(Visibility.PublicStory(now)).AnyAsync(x => x.IsDemo);
            return (s, nav, cats, counties, hasDemo);
        });
        var (settings, navItems, categories, countyItems, demo) = cached;

        var tz = SiteTimeService.Resolve(settings.TimeZone);
        var localNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tz);
        var launch = settings.LaunchDate == default ? localNow.Date : settings.LaunchDate.Date;
        var volume = Math.Max(1, localNow.Year - launch.Year + 1);
        var number = Math.Max(1, (int)(localNow.Date - launch).TotalDays + 1);
        var domain = string.IsNullOrWhiteSpace(settings.DomainName) ? tenant.Hostname ?? "" : settings.DomainName;

        return new PublicSiteDto(
            settings.WebsiteName, settings.MastheadText, settings.Tagline, settings.Subtitle, settings.GeographicArea, settings.State,
            settings.TopBarRightText,
            localNow.ToString("dddd, MMMM d, yyyy", CultureInfo.GetCultureInfo("en-US")),
            localNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            $"Vol. {Roman(volume)} — No. {number}",
            settings.PrimaryColor, settings.SecondaryColor, settings.BackgroundColor, settings.MastheadFont, settings.BodyFont,
            settings.LogoPath, settings.ContactEmail, settings.FooterContent,
            ParseLinks(settings.SocialMediaLinksJson), ParseLinks(settings.PromoLinksJson),
            navItems, categories, countyItems,
            new SeoDto(settings.SeoTitle, settings.SeoDescription, settings.SeoKeywords, settings.OgImagePath),
            "https://" + domain.ToLowerInvariant(),
            demo);
    }

    // ---------------- Feeds ----------------
    public async Task<StoryFeedDto> GetFeedAsync(string kind, string? slug, int page, int pageSize = 24)
    {
        var now = DateTime.UtcNow;
        var q = db.NewsStories.AsNoTracking().WithRefs().Where(Visibility.PublicStory(now));
        string title;
        string? subtitle = null;
        switch (kind)
        {
            case "category":
                var cat = await db.Categories.AsNoTracking().FirstOrDefaultAsync(c => c.Slug == slug && c.IsActive) ?? throw new NotFoundException("Section not found.");
                q = q.Where(s => s.CategoryId == cat.CategoryId);
                title = cat.Name;
                break;
            case "county":
                var county = await db.Counties.AsNoTracking().FirstOrDefaultAsync(c => c.Slug == slug && c.IsActive) ?? throw new NotFoundException("Section not found.");
                q = q.Where(s => s.CountyId == county.CountyId);
                title = county.Name;
                subtitle = "Good news from across " + county.Name;
                break;
            default:
                title = "Today's Edition";
                break;
        }
        pageSize = Math.Clamp(pageSize, 6, 60);
        page = Math.Max(1, page);
        var total = await q.CountAsync();
        var stories = await q.OrderByDescending(s => s.PublishedDate).ThenByDescending(s => s.StoryId)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        var items = await IntersperseAdsAsync(stories.Select(s => Mapping.ToPublic(s)).ToList(), page);
        return new StoryFeedDto(title, subtitle, items, page, pageSize, total);
    }

    private async Task<List<FeedItemDto>> IntersperseAdsAsync(List<PublicStoryDto> stories, int page)
    {
        var settings = await db.SiteSettings.AsNoTracking().FirstAsync();
        var items = new List<FeedItemDto>();
        var ads = settings.AdFrequency > 0
            ? await db.Advertisements.AsNoTracking().Where(Visibility.RunningAd(DateTime.UtcNow)).Where(a => a.ColumnSpan == 1 || a.ImagePath == null)
                .OrderBy(a => a.DisplayOrder).ThenBy(a => a.AdvertisementId).ToListAsync()
            : [];
        var adIndex = ads.Count > 0 ? (page - 1) % ads.Count : 0;
        for (var i = 0; i < stories.Count; i++)
        {
            items.Add(new FeedItemDto(LayoutItemType.Story, stories[i], null));
            if (ads.Count > 0 && (i + 1) % settings.AdFrequency == 0 && i < stories.Count - 1)
            {
                var ad = ads[adIndex++ % ads.Count] ;
                items.Add(new FeedItemDto(LayoutItemType.Advertisement, null, Mapping.ToPublic(ad) with { ColumnSpan = 1 }));
            }
        }
        return items;
    }

    // ---------------- Back Issues ----------------
    public async Task<BackIssuesDto> GetBackIssuesAsync(int? year, int? month, string? county, string? category, string? search, int page, int pageSize = 30)
    {
        var now = DateTime.UtcNow;
        var tz = await time.GetTimeZoneAsync();
        var q = db.NewsStories.AsNoTracking().WithRefs().Where(Visibility.BackIssueStory(now));

        if (year is >= 2000 and <= 2200)
        {
            var startMonth = month is >= 1 and <= 12 ? month.Value : 1;
            var from = SiteTimeService.StartOfLocalDayUtc(new DateOnly(year.Value, startMonth, 1), tz);
            var toLocal = month is >= 1 and <= 12 ? new DateOnly(year.Value, startMonth, 1).AddMonths(1) : new DateOnly(year.Value + 1, 1, 1);
            var to = SiteTimeService.StartOfLocalDayUtc(toLocal, tz);
            q = q.Where(s => s.PublishedDate >= from && s.PublishedDate < to);
        }
        if (!string.IsNullOrWhiteSpace(county)) q = q.Where(s => s.County != null && s.County.Slug == county);
        if (!string.IsNullOrWhiteSpace(category)) q = q.Where(s => s.Category != null && s.Category.Slug == category);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            if (term.Length > 100) term = term[..100];
            q = q.Where(s => s.Headline.Contains(term) || s.NewsSource.Contains(term) || (s.City != null && s.City.Name.Contains(term)));
        }

        pageSize = Math.Clamp(pageSize, 10, 60);
        page = Math.Max(1, page);
        var total = await q.CountAsync();
        var stories = await q.OrderByDescending(s => s.PublishedDate).ThenByDescending(s => s.StoryId)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();

        var groups = stories
            .GroupBy(s => SiteTimeService.LocalDate(s.PublishedDate!.Value, tz))
            .Select(g => new BackIssueGroupDto(
                g.Key.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                g.Key.ToString("dddd, MMMM d, yyyy", SiteTimeService.Culture),
                g.Select(s => Mapping.ToPublic(s)).ToList()))
            .ToList();

        var firstPublished = await db.NewsStories.AsNoTracking().Where(Visibility.BackIssueStory(now)).MinAsync(s => (DateTime?)s.PublishedDate);
        var years = new List<int>();
        if (firstPublished != null)
        {
            var currentYear = SiteTimeService.LocalDate(now, tz).Year;
            for (var y = currentYear; y >= SiteTimeService.LocalDate(firstPublished.Value, tz).Year; y--) years.Add(y);
        }
        return new BackIssuesDto(groups, page, pageSize, total, years);
    }

    // ---------------- Pages ----------------
    public static IReadOnlyList<string> Paragraphs(string? text) =>
        (text ?? "").Replace("\r\n", "\n").Split("\n\n", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(p => p.Replace('\n', ' ')).ToList();

    public async Task<PublicPageDto> GetPageAsync(string slug)
    {
        var s = await db.SiteSettings.AsNoTracking().FirstOrDefaultAsync() ?? throw new NotFoundException();
        return slug switch
        {
            "about" => new PublicPageDto(slug, "About Us", Paragraphs(s.AboutUsContent)),
            "privacy" => new PublicPageDto(slug, "Privacy Policy", Paragraphs(s.PrivacyPolicy)),
            "terms" => new PublicPageDto(slug, "Terms of Use", Paragraphs(s.TermsAndConditions)),
            "advertise" => new PublicPageDto(slug, "Advertise With Us", Paragraphs(s.AdvertiseContent)),
            "contact" => new PublicPageDto(slug, "Contact Us",
            [
                $"We love hearing from our readers. Questions, corrections, story ideas and advertising inquiries are always welcome.",
                $"Write to the editor at {s.ContactEmail}.",
                "Found a happy story we should share? Use the \"Submit a Happy News Story\" page — our editor reviews every submission."
            ]),
            _ => throw new NotFoundException("Page not found.")
        };
    }

    // ---------------- SEO ----------------
    public async Task<string> GetSitemapXmlAsync()
    {
        var site = await GetSiteAsync();
        var baseUrl = site.CanonicalBaseUrl.TrimEnd('/');
        var paths = new List<(string Path, string Freq, string Priority)>
        {
            ("/", "hourly", "1.0"), ("/back-issues", "daily", "0.7"), ("/submit-story", "monthly", "0.6"),
            ("/about", "monthly", "0.4"), ("/contact", "monthly", "0.3"), ("/advertise", "monthly", "0.3"),
            ("/privacy", "yearly", "0.2"), ("/terms", "yearly", "0.2")
        };
        paths.AddRange(site.Counties.Select(c => ($"/section/{c.Slug}", "daily", "0.8")));
        paths.AddRange(site.Categories.Select(c => ($"/category/{c.Slug}", "daily", "0.7")));
        var sb = new StringBuilder();
        sb.AppendLine("<?xml version=\"1.0\" encoding=\"UTF-8\"?>");
        sb.AppendLine("<urlset xmlns=\"http://www.sitemaps.org/schemas/sitemap/0.9\">");
        var today = site.EditionDateIso;
        foreach (var (path, freq, priority) in paths)
            sb.AppendLine($"  <url><loc>{SecurityElement.Escape(baseUrl + path)}</loc><lastmod>{today}</lastmod><changefreq>{freq}</changefreq><priority>{priority}</priority></url>");
        sb.AppendLine("</urlset>");
        return sb.ToString();
    }

    public async Task<string> GetRobotsTxtAsync()
    {
        var site = await GetSiteAsync();
        return $"User-agent: *\nAllow: /\nDisallow: /wire-room\nDisallow: /api/\n\nSitemap: {site.CanonicalBaseUrl.TrimEnd('/')}/sitemap.xml\n";
    }
}
