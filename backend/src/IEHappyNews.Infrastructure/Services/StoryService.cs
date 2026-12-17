using IEHappyNews.Core;
using IEHappyNews.Core.Dtos;
using IEHappyNews.Core.Entities;
using IEHappyNews.Core.Utilities;
using IEHappyNews.Infrastructure.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace IEHappyNews.Infrastructure.Services;

public class StoryService(AppDbContext db, ICurrentUser user, AuditService audit, LayoutService layout, SiteTimeService time)
{
    public static int SpanFor(HeadlineType t) => t switch { HeadlineType.Lead => 3, HeadlineType.Featured => 2, _ => 1 };

    // ---------------- Queries ----------------
    public async Task<PagedResult<StoryListItemDto>> QueryAsync(StoryQuery q)
    {
        var now = DateTime.UtcNow;
        var query = db.NewsStories.AsNoTracking().AsQueryable();
        query = q.Status switch
        {
            StoryStatusFilter.Published => query.Where(s => !s.IsDeleted && !s.IsArchived && s.IsPublished && s.PublishedDate <= now),
            StoryStatusFilter.Draft => query.Where(s => !s.IsDeleted && !s.IsArchived && !s.IsPublished),
            StoryStatusFilter.Scheduled => query.Where(s => !s.IsDeleted && !s.IsArchived && s.IsPublished && s.PublishedDate > now),
            StoryStatusFilter.Archived => query.Where(s => !s.IsDeleted && s.IsArchived),
            StoryStatusFilter.Deleted => query.Where(s => s.IsDeleted),
            _ => query.Where(s => !s.IsDeleted)
        };
        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var term = q.Search.Trim();
            query = query.Where(s => s.Headline.Contains(term) || s.NewsSource.Contains(term) || s.OriginalArticleUrl.Contains(term) || (s.City != null && s.City.Name.Contains(term)));
        }
        if (q.CategoryId is not null) query = query.Where(s => s.CategoryId == q.CategoryId);
        if (q.CountyId is not null) query = query.Where(s => s.CountyId == q.CountyId);
        if (q.Featured is not null) query = query.Where(s => s.IsFeatured == q.Featured);

        var pageSize = Math.Clamp(q.PageSize, 5, 100);
        var page = Math.Max(1, q.Page);
        var total = await query.CountAsync();
        var rows = await query
            .OrderByDescending(s => s.IsPublished && s.PublishedDate > now) // scheduled first
            .ThenByDescending(s => s.PublishedDate ?? s.CreatedDate)
            .ThenByDescending(s => s.StoryId)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(s => new
            {
                Story = s,
                CategoryName = s.Category != null ? s.Category.Name : null,
                CountyName = s.County != null ? s.County.Name : null,
                CityName = s.City != null ? s.City.Name : null,
                Clicks = db.StoryClicks.Count(c => c.StoryId == s.StoryId && c.IsValid)
            }).ToListAsync();

        var onHome = await layout.StoryIdsOnHomepageAsync();
        var items = rows.Select(r => new StoryListItemDto(
            r.Story.StoryId, r.Story.Headline, r.Story.NewsSource, r.Story.OriginalArticleUrl, r.CategoryName, r.CountyName, r.CityName,
            r.Story.HeadlineType, r.Story.FontSize, r.Story.IsFeatured, r.Story.IsPublished, r.Story.IsArchived, r.Story.IsDeleted, r.Story.IsDemo,
            Visibility.StoryStatus(r.Story, now), r.Story.PublishedDate, r.Story.ModifiedDate, onHome.Contains(r.Story.StoryId), r.Clicks)).ToList();
        return new PagedResult<StoryListItemDto>(items, page, pageSize, total);
    }

    public async Task<StoryDto> GetAsync(int id)
    {
        var s = await db.NewsStories.AsNoTracking().FirstOrDefaultAsync(x => x.StoryId == id) ?? throw new NotFoundException("Story not found.");
        return ToDto(s);
    }

    private static StoryDto ToDto(NewsStory s) => new(
        s.StoryId, s.Headline, s.OriginalArticleUrl, s.NormalizedUrl, s.NewsSource, s.ShortDescription, s.ImageUrl, s.ImageAltText,
        s.CategoryId, s.CountyId, s.CityId, s.HeadlineType, s.ColumnSpan, s.FontSize, s.DisplayOrder, s.IsFeatured, s.IsPublished,
        s.IsArchived, s.IsDeleted, s.IsDemo, Visibility.StoryStatus(s, DateTime.UtcNow), s.PublishedDate, s.ArticleDate, s.SubmittedBy,
        s.ShowContributorName, s.SubmissionId, s.CreatedDate, s.ModifiedDate, s.CreatedBy, s.ModifiedBy);

    // ---------------- Duplicate detection ----------------
    /// <summary>
    /// Checks current, archived, draft and deleted stories plus the permanent published-URL history.
    /// A live (non-deleted) story with the same URL blocks creation; a deleted story or history entry is a warning.
    /// </summary>
    public async Task<DuplicateCheckResult> CheckDuplicateAsync(string? url, int? excludeStoryId = null)
    {
        if (!UrlNormalizer.TryValidatePublicUrl(url, out var uri, out var error))
            throw new AppValidationException("originalArticleUrl", error);
        var normalized = UrlNormalizer.Normalize(uri!);
        var now = DateTime.UtcNow;

        var stories = await db.NewsStories.AsNoTracking()
            .Where(s => s.NormalizedUrl == normalized && (excludeStoryId == null || s.StoryId != excludeStoryId))
            .OrderBy(s => s.IsDeleted).ThenByDescending(s => s.PublishedDate).ToListAsync();
        var history = await db.PublishedUrlHistory.AsNoTracking().FirstOrDefaultAsync(h => h.NormalizedUrl == normalized);
        if (history != null && excludeStoryId != null && history.StoryId == excludeStoryId && stories.Count == 0) history = null;

        var matches = stories.Select(s => new DuplicateMatchDto("Story", s.StoryId, s.Headline, Visibility.StoryStatus(s, now), s.PublishedDate ?? s.CreatedDate)).ToList();
        if (history != null && stories.All(s => s.StoryId != history.StoryId))
            matches.Add(new DuplicateMatchDto("History", history.StoryId, history.Headline, "Previously published", history.FirstPublishedDate));

        if (matches.Count == 0) return new DuplicateCheckResult(false, false, null, normalized, matches);

        var live = stories.FirstOrDefault(s => !s.IsDeleted);
        string message;
        if (live != null)
        {
            var publishedOn = history?.FirstPublishedDate ?? (live.IsPublished ? live.PublishedDate : null);
            message = publishedOn != null
                ? $"This article has already been published on {await time.FormatDateAsync(publishedOn)}."
                : $"This article is already in the Wire Room as a {Visibility.StoryStatus(live, now).ToLowerInvariant()} story (\"{live.Headline}\").";
            return new DuplicateCheckResult(true, true, message, normalized, matches);
        }
        var date = history?.FirstPublishedDate ?? stories.FirstOrDefault()?.PublishedDate;
        message = date != null
            ? $"This article has already been published on {await time.FormatDateAsync(date)}. That story was later deleted — publish it again only if you are sure."
            : "This article was added before and later deleted.";
        return new DuplicateCheckResult(true, false, message, normalized, matches);
    }

    // ---------------- Commands ----------------
    private async Task ValidateRefsAsync(StoryUpsertRequest r)
    {
        if (r.CategoryId is not null && !await db.Categories.AnyAsync(c => c.CategoryId == r.CategoryId))
            throw new AppValidationException("categoryId", "Unknown category.");
        if (r.CountyId is not null && !await db.Counties.AnyAsync(c => c.CountyId == r.CountyId))
            throw new AppValidationException("countyId", "Unknown county.");
        if (r.CityId is not null)
        {
            var city = await db.Cities.AsNoTracking().FirstOrDefaultAsync(c => c.CityId == r.CityId) ?? throw new AppValidationException("cityId", "Unknown city.");
            if (r.CountyId is not null && city.CountyId != r.CountyId) throw new AppValidationException("cityId", "The city is not in the selected county.");
        }
        if (!Enum.IsDefined(r.HeadlineType)) throw new AppValidationException("headlineType", "Choose a headline type.");
        if (!Enum.IsDefined(r.FontSize)) throw new AppValidationException("fontSize", "Choose a headline size.");
    }

    public static string? ValidateImageUrl(string? value)
    {
        var v = TextHelpers.CleanText(value, 1000);
        if (v is null) return null;
        if (v.StartsWith('/') && !v.StartsWith("//") && !v.Contains("..")) return v;
        if (Uri.TryCreate(v, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps) return u.AbsoluteUri;
        throw new AppValidationException("imageUrl", "The image must be an uploaded image or an https:// address.");
    }

    private async Task ApplyAsync(NewsStory s, StoryUpsertRequest r)
    {
        await ValidateRefsAsync(r);
        s.Headline = TextHelpers.CleanRequired(r.Headline, 300, "headline", "Headline");
        s.NewsSource = TextHelpers.CleanRequired(r.NewsSource, 150, "newsSource", "News source");
        s.ShortDescription = TextHelpers.CleanText(r.ShortDescription, 1000);
        s.ImageUrl = ValidateImageUrl(r.ImageUrl);
        s.ImageAltText = TextHelpers.CleanText(r.ImageAltText, 300);
        s.CategoryId = r.CategoryId;
        s.CountyId = r.CountyId;
        s.CityId = r.CityId;
        s.HeadlineType = r.HeadlineType;
        s.ColumnSpan = SpanFor(r.HeadlineType);
        s.FontSize = r.FontSize;
        s.IsFeatured = r.IsFeatured;
        s.ArticleDate = r.ArticleDate?.ToUniversalTime();
        s.SubmittedBy = TextHelpers.CleanText(r.SubmittedBy, 100);
        s.ShowContributorName = r.ShowContributorName && s.SubmittedBy != null;
        s.ModifiedBy = user.UserName;

        var now = DateTime.UtcNow;
        switch (r.PublishAction)
        {
            case PublishAction.PublishNow:
                s.IsPublished = true;
                if (s.PublishedDate is null || s.PublishedDate > now) s.PublishedDate = now;
                break;
            case PublishAction.Schedule:
                var when = r.ScheduledDate?.ToUniversalTime() ?? throw new AppValidationException("scheduledDate", "Choose the date and time to publish.");
                if (when <= now.AddMinutes(1)) throw new AppValidationException("scheduledDate", "The scheduled time must be in the future.");
                s.IsPublished = true;
                s.PublishedDate = when;
                break;
            default:
                s.IsPublished = false;
                if (s.PublishedDate > now) s.PublishedDate = null;
                break;
        }
    }

    private async Task RecordHistoryAsync(NewsStory s)
    {
        if (!s.IsPublished || s.PublishedDate is null) return;
        var exists = await db.PublishedUrlHistory.AnyAsync(h => h.NormalizedUrl == s.NormalizedUrl);
        if (exists) return;
        db.PublishedUrlHistory.Add(new PublishedUrlHistory
        {
            NormalizedUrl = s.NormalizedUrl,
            OriginalUrl = s.OriginalArticleUrl,
            StoryId = s.StoryId,
            Headline = s.Headline,
            FirstPublishedDate = s.PublishedDate.Value
        });
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            db.ChangeTracker.Entries<PublishedUrlHistory>().Where(e => e.State == EntityState.Added).ToList().ForEach(e => e.State = EntityState.Detached);
        }
    }

    public static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException is SqlException sql && (sql.Number == 2601 || sql.Number == 2627);

    public async Task<StoryDto> CreateAsync(StoryUpsertRequest r, int? submissionId = null, bool isDemo = false)
    {
        var dup = await CheckDuplicateAsync(r.OriginalArticleUrl);
        if (dup.IsBlocking || (dup.IsDuplicate && !r.ConfirmDuplicate))
            throw new ConflictException(dup.Message ?? "Duplicate article.", dup);

        var s = new NewsStory
        {
            OriginalArticleUrl = UrlNormalizer.Clean(r.OriginalArticleUrl!),
            NormalizedUrl = dup.NormalizedUrl,
            CreatedBy = user.UserName,
            SubmissionId = submissionId,
            IsDemo = isDemo
        };
        await ApplyAsync(s, r);
        db.NewsStories.Add(s);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            db.Entry(s).State = EntityState.Detached;
            // Another request created the same article at the same moment.
            var again = await CheckDuplicateAsync(r.OriginalArticleUrl);
            throw new ConflictException(again.Message ?? "This article has already been added.", again);
        }
        audit.Log("Create", "NewsStory", s.StoryId, s.Headline);
        await db.SaveChangesAsync();
        await RecordHistoryAsync(s);
        if (r.AddToHomepage && s.IsPublished) await layout.PlaceStoryEverywhereAsync(s);
        return ToDto(s);
    }

    public async Task<StoryDto> UpdateAsync(int id, StoryUpsertRequest r)
    {
        var s = await db.NewsStories.FirstOrDefaultAsync(x => x.StoryId == id && !x.IsDeleted) ?? throw new NotFoundException("Story not found.");
        var urlChanged = false;
        if (!string.IsNullOrWhiteSpace(r.OriginalArticleUrl))
        {
            var cleaned = UrlNormalizer.Clean(r.OriginalArticleUrl);
            var normalized = UrlNormalizer.Normalize(cleaned);
            if (normalized != s.NormalizedUrl)
            {
                var dup = await CheckDuplicateAsync(cleaned, id);
                if (dup.IsBlocking || (dup.IsDuplicate && !r.ConfirmDuplicate)) throw new ConflictException(dup.Message ?? "Duplicate article.", dup);
                s.NormalizedUrl = normalized;
                urlChanged = true;
            }
            s.OriginalArticleUrl = cleaned;
        }
        var wasPublished = s.IsPublished;
        var oldSize = s.FontSize;
        var oldType = s.HeadlineType;
        await ApplyAsync(s, r);
        audit.Log("Update", "NewsStory", s.StoryId, s.Headline + (urlChanged ? " (URL changed)" : ""));
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            throw new ConflictException("Another story already uses this article URL.");
        }
        await RecordHistoryAsync(s);
        if (oldSize != s.FontSize || oldType != s.HeadlineType) await layout.ResetStorySizeAsync(s.StoryId);
        if (!wasPublished && s.IsPublished && r.AddToHomepage) await layout.PlaceStoryEverywhereAsync(s);
        return ToDto(s);
    }

    private async Task<NewsStory> LoadAsync(int id, bool includeDeleted = false)
    {
        return await db.NewsStories.FirstOrDefaultAsync(x => x.StoryId == id && (includeDeleted || !x.IsDeleted))
               ?? throw new NotFoundException("Story not found.");
    }

    public async Task<StoryDto> PublishAsync(int id)
    {
        var s = await LoadAsync(id);
        var now = DateTime.UtcNow;
        s.IsPublished = true;
        s.IsArchived = false;
        if (s.PublishedDate is null || s.PublishedDate > now) s.PublishedDate = now;
        s.ModifiedBy = user.UserName;
        audit.Log("Publish", "NewsStory", id, s.Headline);
        await db.SaveChangesAsync();
        await RecordHistoryAsync(s);
        await layout.PlaceStoryEverywhereAsync(s);
        return ToDto(s);
    }

    public async Task<StoryDto> UnpublishAsync(int id)
    {
        var s = await LoadAsync(id);
        s.IsPublished = false;
        if (s.PublishedDate > DateTime.UtcNow) s.PublishedDate = null;
        s.ModifiedBy = user.UserName;
        audit.Log("Unpublish", "NewsStory", id, s.Headline);
        await db.SaveChangesAsync();
        return ToDto(s);
    }

    public async Task<StoryDto> SetFeaturedAsync(int id, bool featured)
    {
        var s = await LoadAsync(id);
        s.IsFeatured = featured;
        s.ModifiedBy = user.UserName;
        audit.Log(featured ? "Feature" : "Unfeature", "NewsStory", id, s.Headline);
        await db.SaveChangesAsync();
        return ToDto(s);
    }

    public async Task<StoryDto> ArchiveAsync(int id)
    {
        var s = await LoadAsync(id);
        s.IsArchived = true;
        s.ArchivedDate = DateTime.UtcNow;
        s.ModifiedBy = user.UserName;
        audit.Log("Archive", "NewsStory", id, s.Headline);
        await db.SaveChangesAsync();
        await layout.RemoveStoryEverywhereAsync(id);
        return ToDto(s);
    }

    /// <summary>Restores an archived or deleted story. A restored published story returns to the homepage.</summary>
    public async Task<StoryDto> RestoreAsync(int id, bool addToHomepage = true)
    {
        var s = await LoadAsync(id, includeDeleted: true);
        if (s.IsDeleted)
        {
            if (await db.NewsStories.AnyAsync(x => x.StoryId != id && !x.IsDeleted && x.NormalizedUrl == s.NormalizedUrl))
                throw new ConflictException("Another live story already uses this article URL, so this one cannot be restored.");
            s.IsDeleted = false;
            s.DeletedDate = null;
        }
        s.IsArchived = false;
        s.ArchivedDate = null;
        s.ModifiedBy = user.UserName;
        audit.Log("Restore", "NewsStory", id, s.Headline);
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            throw new ConflictException("Another live story already uses this article URL, so this one cannot be restored.");
        }
        if (addToHomepage && s.IsPublished) await layout.PlaceStoryEverywhereAsync(s);
        return ToDto(s);
    }

    public async Task DeleteAsync(int id)
    {
        var s = await LoadAsync(id);
        s.IsDeleted = true;
        s.DeletedDate = DateTime.UtcNow;
        s.ModifiedBy = user.UserName;
        audit.Log("Delete", "NewsStory", id, s.Headline);
        await db.SaveChangesAsync();
        await layout.RemoveStoryEverywhereAsync(id);
    }

    /// <summary>Archives stories older than the configured number of days, when automatic archiving is enabled.</summary>
    public async Task<int> AutoArchiveAsync()
    {
        var settings = await db.SiteSettings.AsNoTracking().FirstOrDefaultAsync();
        if (settings is null || !settings.AutoArchiveEnabled || settings.AutoArchiveDays < 1) return 0;
        var cutoff = DateTime.UtcNow.AddDays(-settings.AutoArchiveDays);
        var stale = await db.NewsStories.Where(s => !s.IsDeleted && !s.IsArchived && s.IsPublished && s.PublishedDate < cutoff).ToListAsync();
        foreach (var s in stale)
        {
            s.IsArchived = true;
            s.ArchivedDate = DateTime.UtcNow;
            s.ModifiedBy = "auto-archive";
        }
        if (stale.Count > 0)
        {
            audit.Log("AutoArchive", "NewsStory", null, $"{stale.Count} stories archived (older than {settings.AutoArchiveDays} days)");
            await db.SaveChangesAsync();
            foreach (var s in stale) await layout.RemoveStoryEverywhereAsync(s.StoryId);
        }
        return stale.Count;
    }

    public async Task<int> RemoveDemoContentAsync()
    {
        var demo = await db.NewsStories.Where(s => s.IsDemo && !s.IsDeleted).ToListAsync();
        foreach (var s in demo)
        {
            s.IsDeleted = true;
            s.DeletedDate = DateTime.UtcNow;
        }
        audit.Log("RemoveDemoContent", "NewsStory", null, $"{demo.Count} demonstration stories removed");
        await db.SaveChangesAsync();
        foreach (var s in demo) await layout.RemoveStoryEverywhereAsync(s.StoryId);
        // Demo URLs should never block real stories later.
        var demoUrls = demo.Select(d => d.NormalizedUrl).ToList();
        await db.PublishedUrlHistory.Where(h => demoUrls.Contains(h.NormalizedUrl)).ExecuteDeleteAsync();
        return demo.Count;
    }
}
