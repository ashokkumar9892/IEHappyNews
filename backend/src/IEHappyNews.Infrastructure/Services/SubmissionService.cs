using System.Text.Json;
using IEHappyNews.Core;
using IEHappyNews.Core.Dtos;
using IEHappyNews.Core.Entities;
using IEHappyNews.Core.Utilities;
using IEHappyNews.Infrastructure.Data;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace IEHappyNews.Infrastructure.Services;

public class SubmissionService(
    AppDbContext db,
    ITenantContext tenant,
    ICurrentUser user,
    AuditService audit,
    StoryService stories,
    VisitorHasher hasher,
    SiteTimeService time,
    IDataProtectionProvider dataProtection,
    SubmissionAlertService alerts,
    ILogger<SubmissionService> logger)
{
    public const string ThankYouMessage = "Thank you for sharing some good news! Our editor will review your submission before publication.";
    private static readonly TimeSpan MinFillTime = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan MaxTokenAge = TimeSpan.FromHours(12);
    public const int MaxPerVisitorPerDay = 10;

    private IDataProtector Protector => dataProtection.CreateProtector("IEHappyNews.SubmissionForm.v1");

    private sealed record FormToken(int SiteId, long IssuedTicks);

    /// <summary>A signed, time-stamped token issued when the form is displayed. Bots that post directly, or too fast, are rejected.</summary>
    public SubmissionTokenDto IssueToken() =>
        new(Protector.Protect(JsonSerializer.Serialize(new FormToken(tenant.RequireSiteId(), DateTime.UtcNow.Ticks))));

    public async Task<PublicSubmissionResult> SubmitAsync(PublicSubmissionRequest r, TrafficInfo traffic)
    {
        var siteId = tenant.RequireSiteId();

        // Honeypot: real visitors never see or fill the "website" field. Pretend success so bots learn nothing.
        if (!string.IsNullOrWhiteSpace(r.Website))
        {
            logger.LogInformation("Submission honeypot triggered for site {SiteId}", siteId);
            return new PublicSubmissionResult(true, ThankYouMessage);
        }

        if (!ValidateToken(r.FormToken, siteId, out var tokenError))
            throw new AppValidationException("formToken", tokenError);

        if (TrafficClassifier.IsBot(traffic.UserAgent))
            throw new AppValidationException("url", "Your submission could not be accepted. Please try again from a web browser.");

        if (!UrlNormalizer.TryValidatePublicUrl(r.Url, out var uri, out var urlError))
            throw new AppValidationException("url", urlError);
        var normalized = UrlNormalizer.Normalize(uri!);
        var settings = await db.SiteSettings.AsNoTracking().FirstAsync();
        var ownHost = settings.DomainName.ToLowerInvariant().Replace("www.", "");
        if (ownHost.Length > 0 && normalized.StartsWith(ownHost, StringComparison.OrdinalIgnoreCase))
            throw new AppValidationException("url", "Please share a link to the original news article, not a page on our website.");

        var today = await time.TodayAsync();
        var submitter = hasher.Hash(siteId, traffic.IpAddress, "submission", today);
        var since = DateTime.UtcNow.AddHours(-24);
        if (await db.StorySubmissions.CountAsync(s => s.SubmitterHash == submitter && s.CreatedDate >= since) >= MaxPerVisitorPerDay)
            throw new AppValidationException("url", "Thank you for all your submissions today! Please come back tomorrow to share more.");

        // Duplicate detection: already published, or already waiting for review.
        if (await db.NewsStories.AnyAsync(s => s.NormalizedUrl == normalized && !s.IsDeleted && s.IsPublished)
            || await db.PublishedUrlHistory.AnyAsync(h => h.NormalizedUrl == normalized))
            return new PublicSubmissionResult(false, "Great minds think alike! That story has already appeared in our newspaper. Thank you for sharing it.");
        if (await db.StorySubmissions.AnyAsync(s => s.NormalizedUrl == normalized && (s.Status == SubmissionStatus.Pending || s.Status == SubmissionStatus.Approved)))
            return new PublicSubmissionResult(false, "Thank you! Another reader has already shared that story, and it is waiting for our editor's review.");

        var name = TextHelpers.CleanText(r.ContributorName, 100);
        var submission = new StorySubmission
        {
            OriginalUrl = UrlNormalizer.Clean(uri!.AbsoluteUri),
            NormalizedUrl = normalized,
            SuggestedHeadline = TextHelpers.CleanText(r.SuggestedHeadline, 300),
            ContributorName = name,
            AllowNameDisplay = r.AllowNameDisplay && name != null,
            Comments = TextHelpers.CleanText(r.Comments, 2000),
            Status = SubmissionStatus.Pending,
            SubmitterHash = submitter
        };
        db.StorySubmissions.Add(submission);
        await db.SaveChangesAsync();
        alerts.QueueAlert(submission.SubmissionId);
        return new PublicSubmissionResult(true, ThankYouMessage);
    }

    private bool ValidateToken(string? token, int siteId, out string error)
    {
        error = "This form has expired. Please reload the page and try again.";
        if (string.IsNullOrWhiteSpace(token)) return false;
        try
        {
            var t = JsonSerializer.Deserialize<FormToken>(Protector.Unprotect(token));
            if (t is null || t.SiteId != siteId) return false;
            var age = DateTime.UtcNow - new DateTime(t.IssuedTicks, DateTimeKind.Utc);
            if (age < MinFillTime) { error = "That was fast! Please take a moment and submit again."; return false; }
            return age <= MaxTokenAge;
        }
        catch (Exception)
        {
            return false;
        }
    }

    // ---------------- Wire Room ----------------
    public async Task<SubmissionCountsDto> CountsAsync()
    {
        var counts = await db.StorySubmissions.AsNoTracking().GroupBy(s => s.Status).Select(g => new { g.Key, Count = g.Count() }).ToListAsync();
        int C(SubmissionStatus s) => counts.FirstOrDefault(c => c.Key == s)?.Count ?? 0;
        return new SubmissionCountsDto(C(SubmissionStatus.Pending), C(SubmissionStatus.Approved), C(SubmissionStatus.Rejected), C(SubmissionStatus.Spam), C(SubmissionStatus.Published));
    }

    public async Task<PagedResult<SubmissionDto>> ListAsync(SubmissionStatus? status, int page, int pageSize)
    {
        var q = db.StorySubmissions.AsNoTracking().AsQueryable();
        if (status != null) q = q.Where(s => s.Status == status);
        pageSize = Math.Clamp(pageSize, 5, 100);
        page = Math.Max(1, page);
        var total = await q.CountAsync();
        var rows = await q.OrderByDescending(s => s.CreatedDate).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        var list = new List<SubmissionDto>();
        foreach (var s in rows) list.Add(await ToDtoAsync(s));
        return new PagedResult<SubmissionDto>(list, page, pageSize, total);
    }

    public async Task<SubmissionDto> GetAsync(int id)
    {
        var s = await db.StorySubmissions.AsNoTracking().FirstOrDefaultAsync(x => x.SubmissionId == id) ?? throw new NotFoundException("Submission not found.");
        return await ToDtoAsync(s);
    }

    private async Task<SubmissionDto> ToDtoAsync(StorySubmission s)
    {
        DuplicateCheckResult dup;
        if (s.Status == SubmissionStatus.Published) dup = new DuplicateCheckResult(false, false, null, s.NormalizedUrl, []);
        else
        {
            try { dup = await stories.CheckDuplicateAsync(s.OriginalUrl); }
            catch (AppValidationException) { dup = new DuplicateCheckResult(false, false, null, s.NormalizedUrl, []); }
        }
        return new SubmissionDto(s.SubmissionId, s.OriginalUrl, UrlNormalizer.HostOf(s.OriginalUrl), s.SuggestedHeadline, s.ContributorName,
            s.AllowNameDisplay, s.Comments, s.Status, s.AdminNotes, s.EditedHeadline, s.NewsSource, s.CategoryId, s.CountyId, s.CityId,
            s.ReviewedBy, s.ReviewedDate, s.StoryId, s.CreatedDate, dup);
    }

    public async Task<SubmissionDto> UpdateAsync(int id, SubmissionUpdateRequest r)
    {
        var s = await db.StorySubmissions.FirstOrDefaultAsync(x => x.SubmissionId == id) ?? throw new NotFoundException("Submission not found.");
        if (s.Status == SubmissionStatus.Published) throw new ConflictException("This submission has already been published.");
        if (r.CategoryId != null && !await db.Categories.AnyAsync(c => c.CategoryId == r.CategoryId)) throw new AppValidationException("categoryId", "Unknown category.");
        if (r.CountyId != null && !await db.Counties.AnyAsync(c => c.CountyId == r.CountyId)) throw new AppValidationException("countyId", "Unknown county.");
        if (r.CityId != null && !await db.Cities.AnyAsync(c => c.CityId == r.CityId)) throw new AppValidationException("cityId", "Unknown city.");
        s.EditedHeadline = TextHelpers.CleanText(r.EditedHeadline, 300);
        s.NewsSource = TextHelpers.CleanText(r.NewsSource, 150);
        s.CategoryId = r.CategoryId;
        s.CountyId = r.CountyId;
        s.CityId = r.CityId;
        s.AdminNotes = TextHelpers.CleanText(r.AdminNotes, 2000);
        audit.Log("Update", "StorySubmission", id);
        await db.SaveChangesAsync();
        return await ToDtoAsync(s);
    }

    public async Task<SubmissionDto> SetStatusAsync(int id, SubmissionStatusRequest r)
    {
        var s = await db.StorySubmissions.FirstOrDefaultAsync(x => x.SubmissionId == id) ?? throw new NotFoundException("Submission not found.");
        if (s.Status == SubmissionStatus.Published) throw new ConflictException("This submission has already been published as a story.");
        if (r.Status is not (SubmissionStatus.Pending or SubmissionStatus.Approved or SubmissionStatus.Rejected or SubmissionStatus.Spam))
            throw new AppValidationException("status", "Use the Publish action to publish a submission.");
        s.Status = r.Status;
        if (r.AdminNotes != null) s.AdminNotes = TextHelpers.CleanText(r.AdminNotes, 2000);
        s.ReviewedBy = user.UserName;
        s.ReviewedDate = DateTime.UtcNow;
        audit.Log(r.Status.ToString(), "StorySubmission", id);
        await db.SaveChangesAsync();
        return await ToDtoAsync(s);
    }

    /// <summary>Converts the submission into a news story (no retyping) and marks it Published. Duplicate publication is prevented.</summary>
    public async Task<StoryDto> PublishAsync(int id, StoryUpsertRequest request)
    {
        var s = await db.StorySubmissions.FirstOrDefaultAsync(x => x.SubmissionId == id) ?? throw new NotFoundException("Submission not found.");
        if (s.Status == SubmissionStatus.Published || s.StoryId != null) throw new ConflictException("This submission has already been published.");
        if (s.Status == SubmissionStatus.Spam) throw new ConflictException("Submissions marked as spam cannot be published.");

        var r = request with
        {
            OriginalArticleUrl = string.IsNullOrWhiteSpace(request.OriginalArticleUrl) ? s.OriginalUrl : request.OriginalArticleUrl,
            SubmittedBy = request.SubmittedBy ?? s.ContributorName,
            ShowContributorName = request.SubmittedBy != null ? request.ShowContributorName : s.AllowNameDisplay
        };
        var story = await stories.CreateAsync(r, s.SubmissionId);
        s.Status = story.IsPublished ? SubmissionStatus.Published : SubmissionStatus.Approved;
        s.StoryId = story.StoryId;
        s.ReviewedBy = user.UserName;
        s.ReviewedDate = DateTime.UtcNow;
        audit.Log("Publish", "StorySubmission", id, $"Story {story.StoryId}");
        await db.SaveChangesAsync();
        return story;
    }
}
