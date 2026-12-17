using System.Globalization;
using System.Text;
using IEHappyNews.Core;
using IEHappyNews.Core.Dtos;
using IEHappyNews.Core.Entities;
using IEHappyNews.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace IEHappyNews.Infrastructure.Services;

/// <summary>
/// Internal, privacy-conscious analytics. Raw IPs are never stored; visitors are counted using a
/// daily-rotating keyed hash. Bot traffic, rapid repeat clicks and click floods are recorded but marked invalid,
/// so reports show both raw and estimated valid numbers. Analytics never block navigation.
/// </summary>
public class AnalyticsService(
    AppDbContext db,
    ITenantContext tenant,
    VisitorHasher hasher,
    SiteTimeService time,
    LayoutService layout,
    ILogger<AnalyticsService> logger)
{
    public static readonly TimeSpan RepeatWindow = TimeSpan.FromSeconds(30);
    public static readonly TimeSpan FloodWindow = TimeSpan.FromMinutes(10);
    public const int FloodLimit = 25;
    public static readonly TimeSpan ImpressionWindow = TimeSpan.FromMinutes(30);

    private async Task<(int SiteId, DateTime Now, DateOnly Day, string Visitor, bool IsBot)> ContextAsync(TrafficInfo t)
    {
        var siteId = tenant.RequireSiteId();
        var now = DateTime.UtcNow;
        var tz = await time.GetTimeZoneAsync();
        var day = SiteTimeService.LocalDate(now, tz);
        return (siteId, now, day, hasher.Hash(siteId, t.IpAddress, t.UserAgent, day), TrafficClassifier.IsBot(t.UserAgent));
    }

    private static string? RefPath(string? referrer)
    {
        if (string.IsNullOrWhiteSpace(referrer) || !Uri.TryCreate(referrer, UriKind.Absolute, out var u)) return null;
        var p = u.AbsolutePath;
        return p.Length > 400 ? p[..400] : p;
    }

    // ---------------- Recording ----------------
    public async Task RecordPageViewAsync(PageViewRequest r, TrafficInfo t)
    {
        if (t.IsAdmin) return;
        try
        {
            var c = await ContextAsync(t);
            var path = string.IsNullOrWhiteSpace(r.Path) ? "/" : r.Path.Trim();
            if (!path.StartsWith('/') || path.StartsWith("/wire-room", StringComparison.OrdinalIgnoreCase)) return;
            if (path.Length > 400) path = path[..400];
            string? refHost = null;
            if (Uri.TryCreate(r.Referrer, UriKind.Absolute, out var refUri) && !string.Equals(refUri.Host, tenant.Hostname, StringComparison.OrdinalIgnoreCase))
                refHost = refUri.Host.ToLowerInvariant();
            db.PageViews.Add(new PageView
            {
                VisitorHash = c.Visitor, OccurredAt = c.Now, LocalDate = c.Day, IsBot = c.IsBot, IsValid = !c.IsBot,
                Path = path, ReferrerHost = refHost, DeviceType = TrafficClassifier.DeviceType(t.UserAgent)
            });
            await db.SaveChangesAsync();
        }
        catch (Exception ex) { logger.LogWarning(ex, "Failed to record page view"); }
    }

    /// <summary>Returns the destination for a published story and records the click. Never accepts a URL from the client.</summary>
    public async Task<string?> StoryRedirectAsync(int storyId, TrafficInfo t)
    {
        var now = DateTime.UtcNow;
        var story = await db.NewsStories.AsNoTracking()
            .Where(s => s.StoryId == storyId && !s.IsDeleted && s.IsPublished && s.PublishedDate <= now)
            .Select(s => new { s.StoryId, s.OriginalArticleUrl }).FirstOrDefaultAsync();
        if (story is null)
        {
            // Editors may follow links from the Wire Room for drafts and scheduled stories (not recorded).
            if (!t.IsAdmin) return null;
            return await db.NewsStories.AsNoTracking().Where(s => s.StoryId == storyId && !s.IsDeleted).Select(s => s.OriginalArticleUrl).FirstOrDefaultAsync();
        }
        if (!t.IsAdmin)
        {
            try
            {
                var c = await ContextAsync(t);
                var valid = !c.IsBot && await IsValidClickAsync(db.StoryClicks, x => x.StoryId == storyId, c.Visitor, c.Now);
                db.StoryClicks.Add(new StoryClick
                {
                    StoryId = storyId, VisitorHash = c.Visitor, OccurredAt = c.Now, LocalDate = c.Day, IsBot = c.IsBot, IsValid = valid,
                    ReferrerPath = RefPath(t.Referrer)
                });
                await db.SaveChangesAsync();
            }
            catch (Exception ex) { logger.LogWarning(ex, "Failed to record story click {StoryId}", storyId); }
        }
        return story.OriginalArticleUrl;
    }

    public async Task<string?> AdRedirectAsync(int adId, TrafficInfo t)
    {
        var ad = await db.Advertisements.AsNoTracking()
            .Where(a => a.AdvertisementId == adId && !a.IsDeleted)
            .Select(a => new { a.AdvertisementId, a.DestinationUrl, a.IsActive, a.StartDate, a.EndDate }).FirstOrDefaultAsync();
        if (ad is null) return null;
        var now = DateTime.UtcNow;
        var running = ad.IsActive && (ad.StartDate == null || ad.StartDate <= now) && (ad.EndDate == null || ad.EndDate >= now);
        if (!t.IsAdmin && running)
        {
            try
            {
                var c = await ContextAsync(t);
                var valid = !c.IsBot && await IsValidClickAsync(db.AdvertisementClicks, x => x.AdvertisementId == adId, c.Visitor, c.Now);
                db.AdvertisementClicks.Add(new AdvertisementClick
                {
                    AdvertisementId = adId, VisitorHash = c.Visitor, OccurredAt = c.Now, LocalDate = c.Day, IsBot = c.IsBot, IsValid = valid,
                    ReferrerPath = RefPath(t.Referrer)
                });
                await db.SaveChangesAsync();
            }
            catch (Exception ex) { logger.LogWarning(ex, "Failed to record advertisement click {AdId}", adId); }
        }
        return ad.DestinationUrl;
    }

    private static async Task<bool> IsValidClickAsync<T>(IQueryable<T> clicks, System.Linq.Expressions.Expression<Func<T, bool>> sameItem, string visitor, DateTime now)
        where T : AnalyticsEvent
    {
        var repeatSince = now - RepeatWindow;
        if (await clicks.Where(sameItem).AnyAsync(c => c.VisitorHash == visitor && c.OccurredAt >= repeatSince)) return false;
        var floodSince = now - FloodWindow;
        return await clicks.CountAsync(c => c.VisitorHash == visitor && c.OccurredAt >= floodSince) < FloodLimit;
    }

    public async Task RecordImpressionsAsync(ImpressionRequest r, TrafficInfo t)
    {
        if (t.IsAdmin || r.AdvertisementIds is null || r.AdvertisementIds.Count == 0) return;
        try
        {
            var ids = r.AdvertisementIds.Distinct().Take(20).ToList();
            var c = await ContextAsync(t);
            var running = await db.Advertisements.AsNoTracking().Where(Visibility.RunningAd(c.Now)).Where(a => ids.Contains(a.AdvertisementId))
                .Select(a => a.AdvertisementId).ToListAsync();
            if (running.Count == 0) return;
            var since = c.Now - ImpressionWindow;
            var recent = await db.AdvertisementImpressions.AsNoTracking()
                .Where(i => i.VisitorHash == c.Visitor && i.OccurredAt >= since && running.Contains(i.AdvertisementId))
                .Select(i => i.AdvertisementId).Distinct().ToListAsync();
            var path = r.Path is { Length: > 400 } ? r.Path[..400] : r.Path;
            foreach (var id in running)
            {
                db.AdvertisementImpressions.Add(new AdvertisementImpression
                {
                    AdvertisementId = id, VisitorHash = c.Visitor, OccurredAt = c.Now, LocalDate = c.Day, IsBot = c.IsBot,
                    IsValid = !c.IsBot && !recent.Contains(id), Path = path
                });
            }
            await db.SaveChangesAsync();
        }
        catch (Exception ex) { logger.LogWarning(ex, "Failed to record impressions"); }
    }

    // ---------------- Reporting ----------------
    public async Task<(DateOnly From, DateOnly To)> ResolveRangeAsync(string? range, DateOnly? from, DateOnly? to)
    {
        var today = await time.TodayAsync();
        return (range ?? "last7").ToLowerInvariant() switch
        {
            "today" => (today, today),
            "yesterday" => (today.AddDays(-1), today.AddDays(-1)),
            "last30" => (today.AddDays(-29), today),
            "thismonth" => (new DateOnly(today.Year, today.Month, 1), today),
            "lastmonth" => (new DateOnly(today.Year, today.Month, 1).AddMonths(-1), new DateOnly(today.Year, today.Month, 1).AddDays(-1)),
            "custom" when from != null && to != null => from <= to ? (from.Value, to.Value) : (to.Value, from.Value),
            _ => (today.AddDays(-6), today)
        };
    }

    private async Task<List<DailyPointDto>> DailyAsync(DateOnly from, DateOnly to)
    {
        var pv = await db.PageViews.AsNoTracking().Where(x => x.LocalDate >= from && x.LocalDate <= to && x.IsValid)
            .GroupBy(x => x.LocalDate).Select(g => new { g.Key, Views = g.LongCount(), Visitors = g.Select(x => x.VisitorHash).Distinct().LongCount() }).ToListAsync();
        var sc = await db.StoryClicks.AsNoTracking().Where(x => x.LocalDate >= from && x.LocalDate <= to && x.IsValid)
            .GroupBy(x => x.LocalDate).Select(g => new { g.Key, N = g.LongCount() }).ToListAsync();
        var ac = await db.AdvertisementClicks.AsNoTracking().Where(x => x.LocalDate >= from && x.LocalDate <= to && x.IsValid)
            .GroupBy(x => x.LocalDate).Select(g => new { g.Key, N = g.LongCount() }).ToListAsync();
        var ai = await db.AdvertisementImpressions.AsNoTracking().Where(x => x.LocalDate >= from && x.LocalDate <= to && x.IsValid)
            .GroupBy(x => x.LocalDate).Select(g => new { g.Key, N = g.LongCount() }).ToListAsync();

        var list = new List<DailyPointDto>();
        for (var d = from; d <= to; d = d.AddDays(1))
        {
            var p = pv.FirstOrDefault(x => x.Key == d);
            list.Add(new DailyPointDto(d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), p?.Views ?? 0, p?.Visitors ?? 0,
                sc.FirstOrDefault(x => x.Key == d)?.N ?? 0, ac.FirstOrDefault(x => x.Key == d)?.N ?? 0, ai.FirstOrDefault(x => x.Key == d)?.N ?? 0));
        }
        return list;
    }

    private async Task<List<TopItemDto>> TopStoriesAsync(DateOnly from, DateOnly to, int take)
    {
        var rows = await db.StoryClicks.AsNoTracking().Where(x => x.LocalDate >= from && x.LocalDate <= to)
            .GroupBy(x => x.StoryId)
            .Select(g => new { StoryId = g.Key, Raw = g.LongCount(), Valid = g.LongCount(x => x.IsValid) })
            .OrderByDescending(x => x.Valid).ThenByDescending(x => x.Raw).Take(take).ToListAsync();
        var ids = rows.Select(r => r.StoryId).ToList();
        var stories = await db.NewsStories.AsNoTracking().Where(s => ids.Contains(s.StoryId)).ToDictionaryAsync(s => s.StoryId, s => new { s.Headline, s.NewsSource });
        return rows.Select(r => new TopItemDto(r.StoryId, stories.TryGetValue(r.StoryId, out var s) ? s.Headline : $"Story #{r.StoryId}",
            stories.TryGetValue(r.StoryId, out var s2) ? s2.NewsSource : null, r.Raw, r.Valid, 0, 0)).ToList();
    }

    private async Task<List<TopItemDto>> TopAdsAsync(DateOnly from, DateOnly to, int take)
    {
        var clicks = await db.AdvertisementClicks.AsNoTracking().Where(x => x.LocalDate >= from && x.LocalDate <= to)
            .GroupBy(x => x.AdvertisementId).Select(g => new { Id = g.Key, Raw = g.LongCount(), Valid = g.LongCount(x => x.IsValid) }).ToListAsync();
        var imps = await db.AdvertisementImpressions.AsNoTracking().Where(x => x.LocalDate >= from && x.LocalDate <= to && x.IsValid)
            .GroupBy(x => x.AdvertisementId).Select(g => new { Id = g.Key, N = g.LongCount() }).ToListAsync();
        var ads = await db.Advertisements.AsNoTracking().Where(a => !a.IsDeleted)
            .Select(a => new { a.AdvertisementId, a.AdvertisementName, a.AdvertiserName }).ToListAsync();
        return ads.Select(a =>
            {
                var c = clicks.FirstOrDefault(x => x.Id == a.AdvertisementId);
                var i = imps.FirstOrDefault(x => x.Id == a.AdvertisementId)?.N ?? 0;
                var valid = c?.Valid ?? 0;
                return new TopItemDto(a.AdvertisementId, a.AdvertisementName, a.AdvertiserName, c?.Raw ?? 0, valid, i, i == 0 ? 0 : Math.Round(valid * 100m / i, 2));
            })
            .Where(x => x.Clicks > 0 || x.Impressions > 0)
            .OrderByDescending(x => x.ValidClicks).ThenByDescending(x => x.Impressions).Take(take).ToList();
    }

    public async Task<AnalyticsSummaryDto> SummaryAsync(string? range, DateOnly? fromInput, DateOnly? toInput)
    {
        var (from, to) = await ResolveRangeAsync(range, fromInput, toInput);
        if (to.DayNumber - from.DayNumber > 366) from = to.AddDays(-366);

        var daily = await DailyAsync(from, to);
        var visitors = await db.PageViews.AsNoTracking().Where(x => x.LocalDate >= from && x.LocalDate <= to && x.IsValid)
            .Select(x => new { x.LocalDate, x.VisitorHash }).Distinct().LongCountAsync();
        var storyRaw = await db.StoryClicks.AsNoTracking().LongCountAsync(x => x.LocalDate >= from && x.LocalDate <= to);
        var adRaw = await db.AdvertisementClicks.AsNoTracking().LongCountAsync(x => x.LocalDate >= from && x.LocalDate <= to);
        var topAds = await TopAdsAsync(from, to, 50);
        var advertisers = topAds.GroupBy(a => a.Subtitle ?? "")
            .Select((g, idx) =>
            {
                var imps = g.Sum(x => x.Impressions);
                var valid = g.Sum(x => x.ValidClicks);
                return new TopItemDto(idx + 1, g.Key, $"{g.Count()} ad(s)", g.Sum(x => x.Clicks), valid, imps, imps == 0 ? 0 : Math.Round(valid * 100m / imps, 2));
            })
            .OrderByDescending(x => x.ValidClicks).ToList();
        var pages = await db.PageViews.AsNoTracking().Where(x => x.LocalDate >= from && x.LocalDate <= to && x.IsValid)
            .GroupBy(x => x.Path).Select(g => new { Path = g.Key, N = g.LongCount() }).OrderByDescending(x => x.N).Take(10).ToListAsync();

        var impressions = daily.Sum(d => d.AdImpressions);
        var adValid = daily.Sum(d => d.AdClicks);
        return new AnalyticsSummaryDto(
            from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), to.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            daily.Sum(d => d.PageViews), visitors, storyRaw, daily.Sum(d => d.StoryClicks), impressions, adRaw, adValid,
            impressions == 0 ? 0 : Math.Round(adValid * 100m / impressions, 2),
            daily, await TopStoriesAsync(from, to, 15), topAds.Take(15).ToList(), advertisers,
            pages.Select((p, i) => new TopItemDto(i + 1, p.Path, null, p.N, p.N, 0, 0)).ToList());
    }

    public async Task<DashboardDto> DashboardAsync()
    {
        var now = DateTime.UtcNow;
        var tz = await time.GetTimeZoneAsync();
        var today = SiteTimeService.LocalDate(now, tz);
        var startOfToday = SiteTimeService.StartOfLocalDayUtc(today, tz);
        var stories = db.NewsStories.AsNoTracking().Where(s => !s.IsDeleted);

        var daily = await DailyAsync(today.AddDays(-13), today);
        var todayPoint = daily[^1];
        var last7 = daily.TakeLast(7).Sum(d => d.StoryClicks + d.AdClicks);
        var since30 = today.AddDays(-29);
        var last30 = await db.StoryClicks.AsNoTracking().LongCountAsync(x => x.LocalDate >= since30 && x.IsValid)
                     + await db.AdvertisementClicks.AsNoTracking().LongCountAsync(x => x.LocalDate >= since30 && x.IsValid);
        var editor = await layout.GetEditorAsync();

        return new DashboardDto(
            await stories.CountAsync(s => s.IsPublished && !s.IsArchived && s.PublishedDate <= now),
            await stories.CountAsync(s => s.IsPublished && s.PublishedDate >= startOfToday && s.PublishedDate <= now),
            await db.StorySubmissions.AsNoTracking().CountAsync(s => s.Status == SubmissionStatus.Pending),
            await stories.CountAsync(s => s.IsArchived),
            await db.Advertisements.AsNoTracking().Where(Visibility.RunningAd(now)).CountAsync(),
            await stories.CountAsync(s => s.IsPublished && !s.IsArchived && s.PublishedDate > now),
            await stories.CountAsync(s => !s.IsPublished && !s.IsArchived),
            todayPoint.Visitors, todayPoint.PageViews, todayPoint.StoryClicks, todayPoint.AdClicks,
            last7, last30,
            await TopStoriesAsync(since30, today, 5),
            (await TopAdsAsync(since30, today, 5)),
            daily,
            editor.HasUnpublishedChanges,
            await stories.AnyAsync(s => s.IsDemo));
    }

    // ---------------- CSV ----------------
    private static string Csv(string? v)
    {
        v ??= "";
        // Neutralize spreadsheet formulas (CSV injection) and quote every field.
        if (v.Length > 0 && "=+-@\t\r".Contains(v[0])) v = "'" + v;
        return "\"" + v.Replace("\"", "\"\"") + "\"";
    }

    public async Task<(string FileName, string Content)> ExportCsvAsync(string type, string? range, DateOnly? from, DateOnly? to)
    {
        var s = await SummaryAsync(range, from, to);
        var sb = new StringBuilder();
        switch (type.ToLowerInvariant())
        {
            case "stories":
                sb.AppendLine("StoryId,Headline,Source,RawClicks,ValidClicks");
                var stories = await TopStoriesAsync(DateOnly.Parse(s.From, CultureInfo.InvariantCulture), DateOnly.Parse(s.To, CultureInfo.InvariantCulture), 10000);
                foreach (var r in stories) sb.AppendLine(string.Join(',', r.Id, Csv(r.Title), Csv(r.Subtitle), r.Clicks, r.ValidClicks));
                break;
            case "ads":
                sb.AppendLine("AdvertisementId,Advertisement,Advertiser,Impressions,RawClicks,ValidClicks,ClickThroughRatePercent");
                foreach (var r in s.TopAds) sb.AppendLine(string.Join(',', r.Id, Csv(r.Title), Csv(r.Subtitle), r.Impressions, r.Clicks, r.ValidClicks, r.ClickThroughRate.ToString(CultureInfo.InvariantCulture)));
                break;
            default:
                type = "daily";
                sb.AppendLine("Date,PageViews,EstimatedVisitors,StoryClicks,AdImpressions,AdClicks");
                foreach (var d in s.Daily) sb.AppendLine(string.Join(',', d.Date, d.PageViews, d.Visitors, d.StoryClicks, d.AdImpressions, d.AdClicks));
                break;
        }
        return ($"analytics-{type}-{s.From}-to-{s.To}.csv", sb.ToString());
    }
}
