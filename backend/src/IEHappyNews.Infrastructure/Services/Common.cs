using System.Globalization;
using System.Linq.Expressions;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using IEHappyNews.Core;
using IEHappyNews.Core.Dtos;
using IEHappyNews.Core.Entities;
using IEHappyNews.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace IEHappyNews.Infrastructure.Services;

/// <summary>Information about the incoming visitor, collected by the API layer.</summary>
public sealed record TrafficInfo(string? IpAddress, string? UserAgent, string? Referrer, bool IsAdmin);

/// <summary>Rules deciding what the public can see.</summary>
public static class Visibility
{
    public static Expression<Func<NewsStory, bool>> PublicStory(DateTime nowUtc) =>
        s => s.IsPublished && !s.IsArchived && !s.IsDeleted && s.PublishedDate != null && s.PublishedDate <= nowUtc;

    /// <summary>Stories that appear in Back Issues: everything published in the past that is not deleted (archived included).</summary>
    public static Expression<Func<NewsStory, bool>> BackIssueStory(DateTime nowUtc) =>
        s => s.IsPublished && !s.IsDeleted && s.PublishedDate != null && s.PublishedDate <= nowUtc;

    public static Expression<Func<Advertisement, bool>> RunningAd(DateTime nowUtc) =>
        a => a.IsActive && !a.IsDeleted && (a.StartDate == null || a.StartDate <= nowUtc) && (a.EndDate == null || a.EndDate >= nowUtc);

    public static bool IsPublic(NewsStory s, DateTime nowUtc) =>
        s.IsPublished && !s.IsArchived && !s.IsDeleted && s.PublishedDate != null && s.PublishedDate <= nowUtc;

    public static bool IsRunning(Advertisement a, DateTime nowUtc) =>
        a.IsActive && !a.IsDeleted && (a.StartDate == null || a.StartDate <= nowUtc) && (a.EndDate == null || a.EndDate >= nowUtc);

    public static string StoryStatus(NewsStory s, DateTime nowUtc) =>
        s.IsDeleted ? "Deleted"
        : s.IsArchived ? "Archived"
        : !s.IsPublished ? "Draft"
        : s.PublishedDate > nowUtc ? "Scheduled"
        : "Published";

    public static string AdStatus(Advertisement a, DateTime nowUtc) =>
        a.IsDeleted ? "Deleted"
        : !a.IsActive ? "Inactive"
        : a.StartDate > nowUtc ? "Scheduled"
        : a.EndDate < nowUtc ? "Expired"
        : "Running";
}

public static class Mapping
{
    public static PublicStoryDto ToPublic(NewsStory s, HeadlineSize? sizeOverride = null) => new(
        s.StoryId,
        s.Headline,
        $"/api/redirect/story/{s.StoryId}",
        s.NewsSource,
        s.ShortDescription,
        s.ImageUrl,
        s.ImageAltText ?? s.Headline,
        s.Category?.Name,
        s.Category?.Slug,
        s.County?.Name,
        s.City?.Name,
        s.PublishedDate,
        s.ArticleDate,
        s.ShowContributorName && !string.IsNullOrWhiteSpace(s.SubmittedBy) ? s.SubmittedBy : null,
        s.HeadlineType,
        sizeOverride ?? s.FontSize,
        s.IsDemo);

    public static PublicAdDto ToPublic(Advertisement a) => new(
        a.AdvertisementId,
        a.Template,
        a.AdvertiserName,
        a.Headline,
        a.Subheadline,
        a.BodyText,
        a.CallToAction,
        a.DisplayUrl,
        a.ImagePath,
        a.AlternativeText ?? a.AdvertiserName,
        $"/api/redirect/advertisement/{a.AdvertisementId}",
        a.ColumnSpan);

    public static IQueryable<NewsStory> WithRefs(this IQueryable<NewsStory> q) =>
        q.Include(s => s.Category).Include(s => s.County).Include(s => s.City);
}

/// <summary>Per-site time zone helpers. All timestamps are stored in UTC.</summary>
public class SiteTimeService(AppDbContext db, ITenantContext tenant, IMemoryCache cache)
{
    public static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("en-US");

    public async Task<TimeZoneInfo> GetTimeZoneAsync()
    {
        var siteId = tenant.RequireSiteId();
        return await cache.GetOrCreateAsync($"tz:{siteId}", async e =>
        {
            e.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10);
            var id = await db.SiteSettings.AsNoTracking().Select(s => s.TimeZone).FirstOrDefaultAsync();
            return Resolve(id);
        }) ?? Resolve(null);
    }

    public static TimeZoneInfo Resolve(string? id)
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById(string.IsNullOrWhiteSpace(id) ? "America/Los_Angeles" : id); }
        catch { return TimeZoneInfo.FindSystemTimeZoneById("America/Los_Angeles"); }
    }

    public void Invalidate() => cache.Remove($"tz:{tenant.SiteId}");

    public static DateOnly LocalDate(DateTime utc, TimeZoneInfo tz) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), tz));

    /// <summary>UTC instant at which the given local date begins.</summary>
    public static DateTime StartOfLocalDayUtc(DateOnly date, TimeZoneInfo tz) =>
        TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified), tz);

    public async Task<DateOnly> TodayAsync() => LocalDate(DateTime.UtcNow, await GetTimeZoneAsync());

    public async Task<string> FormatDateAsync(DateTime? utc)
    {
        if (utc is null) return "";
        var tz = await GetTimeZoneAsync();
        return TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc.Value, DateTimeKind.Utc), tz).ToString("MMMM d, yyyy", Culture);
    }
}

public class AuditService(AppDbContext db, ICurrentUser user)
{
    /// <summary>Queues an audit record; it is saved together with the caller's next SaveChanges.</summary>
    public void Log(string action, string entityType, object? entityId, string? details = null)
    {
        db.AuditLogs.Add(new AuditLog
        {
            Action = action,
            EntityType = entityType,
            EntityId = entityId?.ToString(),
            Details = details is { Length: > 2000 } ? details[..2000] : details,
            UserId = user.UserId,
            UserName = user.UserName,
            CreatedDate = DateTime.UtcNow
        });
    }

    public async Task<IReadOnlyList<AuditLogDto>> RecentAsync(int take)
    {
        return await db.AuditLogs.AsNoTracking().OrderByDescending(a => a.CreatedDate).Take(Math.Clamp(take, 1, 200))
            .Select(a => new AuditLogDto(a.AuditLogId, a.UserName, a.Action, a.EntityType, a.EntityId, a.Details, a.CreatedDate))
            .ToListAsync();
    }
}

/// <summary>
/// Privacy-conscious visitor identification: a keyed hash of IP + user agent + site + date.
/// The key rotates daily (via the date), so visitors cannot be tracked across days and no raw IP is stored.
/// </summary>
public class VisitorHasher
{
    private readonly byte[] _key;

    public VisitorHasher(IConfiguration config, ILogger<VisitorHasher> logger)
    {
        var secret = config["Analytics:HashSecret"];
        if (string.IsNullOrWhiteSpace(secret) || secret.Length < 16)
        {
            logger.LogWarning("Analytics:HashSecret is not configured; using a random per-process key. Visitor estimates reset when the application restarts.");
            _key = RandomNumberGenerator.GetBytes(32);
        }
        else _key = Encoding.UTF8.GetBytes(secret);
    }

    public string Hash(int siteId, string? ip, string? userAgent, DateOnly day)
    {
        var input = $"{siteId}|{day:yyyyMMdd}|{ip}|{userAgent}";
        var bytes = HMACSHA256.HashData(_key, Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(bytes, 0, 16);
    }
}

public static partial class TrafficClassifier
{
    public static bool IsBot(string? userAgent) =>
        string.IsNullOrWhiteSpace(userAgent) || userAgent.Length < 12 || BotPattern().IsMatch(userAgent);

    public static string DeviceType(string? userAgent)
    {
        if (string.IsNullOrEmpty(userAgent)) return "Unknown";
        if (TabletPattern().IsMatch(userAgent)) return "Tablet";
        if (MobilePattern().IsMatch(userAgent)) return "Mobile";
        return "Desktop";
    }

    [GeneratedRegex(@"bot|crawl|spider|slurp|scrap|fetch|preview|monitor|uptime|headless|phantom|puppeteer|playwright|selenium|lighthouse|curl|wget|python|java/|httpclient|okhttp|go-http|axios|node-fetch|libwww|facebookexternalhit|embedly|whatsapp|telegram|discord|semrush|ahrefs|mj12|dotbot|petalbot|bytespider|gptbot|claudebot|ccbot", RegexOptions.IgnoreCase)]
    private static partial Regex BotPattern();

    [GeneratedRegex(@"ipad|tablet|kindle|silk|playbook|(android(?!.*mobile))", RegexOptions.IgnoreCase)]
    private static partial Regex TabletPattern();

    [GeneratedRegex(@"mobi|iphone|ipod|android|blackberry|opera mini|iemobile", RegexOptions.IgnoreCase)]
    private static partial Regex MobilePattern();
}
