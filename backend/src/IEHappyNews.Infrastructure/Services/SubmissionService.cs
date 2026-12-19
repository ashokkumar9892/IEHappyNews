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
    MediaService media,
    IFileStorage storage,
    ILogger<SubmissionService> logger)
{
    public const string ThankYouMessage = "Thank you for sharing some good news! Our editor will review your submission before publication.";
    private static readonly TimeSpan MinFillTime = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan MaxTokenAge = TimeSpan.FromHours(12);
    public const int MaxPerVisitorPerDay = 10;
    public const int MaxFiles = 3;
    public const int MaxFileBytes = 8 * 1024 * 1024;

    private IDataProtector Protector => dataProtection.CreateProtector("IEHappyNews.SubmissionForm.v1");

    private sealed record FormToken(int SiteId, long IssuedTicks);

    /// <summary>A signed, time-stamped token issued when the form is displayed. Bots that post directly, or too fast, are rejected.</summary>
    public SubmissionTokenDto IssueToken() =>
        new(Protector.Protect(JsonSerializer.Serialize(new FormToken(tenant.RequireSiteId(), DateTime.UtcNow.Ticks))));

    public async Task<PublicSubmissionResult> SubmitAsync(PublicSubmissionRequest r, TrafficInfo traffic, IReadOnlyList<SubmittedFile>? files = null)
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

        files ??= [];
        // The link may be left out only when the reader attaches their own story or photograph.
        string originalUrl = "", normalized = "";
        if (files.Count == 0 || !string.IsNullOrWhiteSpace(r.Url))
        {
            if (!UrlNormalizer.TryValidatePublicUrl(r.Url, out var uri, out var urlError))
                throw new AppValidationException("url", urlError);
            normalized = UrlNormalizer.Normalize(uri!);
            originalUrl = UrlNormalizer.Clean(uri!.AbsoluteUri);
            var settings = await db.SiteSettings.AsNoTracking().FirstAsync();
            var ownHost = settings.DomainName.ToLowerInvariant().Replace("www.", "");
            if (ownHost.Length > 0 && normalized.StartsWith(ownHost, StringComparison.OrdinalIgnoreCase))
                throw new AppValidationException("url", "Please share a link to the original news article, not a page on our website.");
        }

        var today = await time.TodayAsync();
        var submitter = hasher.Hash(siteId, traffic.IpAddress, "submission", today);
        var since = DateTime.UtcNow.AddHours(-24);
        if (await db.StorySubmissions.CountAsync(s => s.SubmitterHash == submitter && s.CreatedDate >= since) >= MaxPerVisitorPerDay)
            throw new AppValidationException("url", "Thank you for all your submissions today! Please come back tomorrow to share more.");

        // Duplicate detection: already published, or already waiting for review.
        if (normalized.Length > 0 && (await db.NewsStories.AnyAsync(s => s.NormalizedUrl == normalized && !s.IsDeleted && s.IsPublished)
            || await db.PublishedUrlHistory.AnyAsync(h => h.NormalizedUrl == normalized)))
            return new PublicSubmissionResult(false, "Great minds think alike! That story has already appeared in our newspaper. Thank you for sharing it.");
        if (normalized.Length > 0 && await db.StorySubmissions.AnyAsync(s => s.NormalizedUrl == normalized && (s.Status == SubmissionStatus.Pending || s.Status == SubmissionStatus.Approved)))
            return new PublicSubmissionResult(false, "Thank you! Another reader has already shared that story, and it is waiting for our editor's review.");

        var attachments = await ReadFilesAsync(files);
        var name = TextHelpers.CleanText(r.ContributorName, 100);
        var submission = new StorySubmission
        {
            OriginalUrl = originalUrl,
            NormalizedUrl = normalized,
            SuggestedHeadline = TextHelpers.CleanText(r.SuggestedHeadline, 300),
            ContributorName = name,
            AllowNameDisplay = r.AllowNameDisplay && name != null,
            Comments = TextHelpers.CleanText(r.Comments, 2000),
            Status = SubmissionStatus.Pending,
            SubmitterHash = submitter
        };
        await SaveAsync(siteId, submission, attachments);
        alerts.QueueAlert(submission.SubmissionId);
        return new PublicSubmissionResult(true, ThankYouMessage);
    }

    private sealed record CheckedFile(string FileName, AttachmentInfo Info, byte[] Content);

    private static async Task<List<CheckedFile>> ReadFilesAsync(IReadOnlyList<SubmittedFile> files)
    {
        if (files.Count > MaxFiles) throw new AppValidationException("files", $"Please attach no more than {MaxFiles} files.");
        var result = new List<CheckedFile>();
        foreach (var f in files)
        {
            var name = MediaService.SafeName(f.FileName);
            if (f.Length <= 0) throw new AppValidationException("files", $"“{name}” is empty.");
            if (f.Length > MaxFileBytes) throw new AppValidationException("files", $"“{name}” is too big. Each file can be up to {MaxFileBytes / 1024 / 1024} MB.");
            using var buffer = new MemoryStream();
            await using (var stream = f.OpenRead()) await stream.CopyToAsync(buffer);
            var content = buffer.ToArray();
            var info = AttachmentInspector.Inspect(content, f.FileName)
                       ?? throw new AppValidationException("files", $"“{name}” can't be accepted. Please attach a JPG, PNG or WEBP photo, or a PDF, Word (.docx) or text (.txt) file.");
            result.Add(new CheckedFile(Path.GetFileNameWithoutExtension(name) + info.Extension, info, content));
        }
        return result;
    }

    /// <summary>Stores the submission and its files together, or nothing at all.</summary>
    private async Task SaveAsync(int siteId, StorySubmission submission, List<CheckedFile> files)
    {
        var stored = new List<string>();
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync();
            db.StorySubmissions.Add(submission);
            await db.SaveChangesAsync();
            foreach (var f in files)
            {
                var storedName = Guid.NewGuid().ToString("N") + f.Info.Extension;
                stored.Add(storedName);
                await storage.SaveAsync(siteId, storedName, new MemoryStream(f.Content), CancellationToken.None);
                db.MediaFiles.Add(new MediaFile
                {
                    StoredFileName = storedName, OriginalFileName = f.FileName, ContentType = f.Info.ContentType, SizeBytes = f.Content.Length,
                    Width = f.Info.Width, Height = f.Info.Height, Purpose = MediaFile.SubmissionPurpose(submission.SubmissionId), CreatedDate = DateTime.UtcNow
                });
            }
            await db.SaveChangesAsync();
            await tx.CommitAsync();
        }
        catch
        {
            foreach (var s in stored) storage.Delete(siteId, s);
            throw;
        }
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
        var purposes = rows.Select(s => MediaFile.SubmissionPurpose(s.SubmissionId)).ToList();
        var files = (await db.MediaFiles.AsNoTracking().Where(m => !m.IsDeleted && purposes.Contains(m.Purpose!)).OrderBy(m => m.MediaFileId).ToListAsync())
            .ToLookup(m => m.Purpose);
        foreach (var s in rows) list.Add(await ToDtoAsync(s, files[MediaFile.SubmissionPurpose(s.SubmissionId)]));
        return new PagedResult<SubmissionDto>(list, page, pageSize, total);
    }

    public async Task<SubmissionDto> GetAsync(int id)
    {
        var s = await db.StorySubmissions.AsNoTracking().FirstOrDefaultAsync(x => x.SubmissionId == id) ?? throw new NotFoundException("Submission not found.");
        return await ToDtoAsync(s);
    }

    private async Task<SubmissionDto> ToDtoAsync(StorySubmission s) => await ToDtoAsync(s, await FilesOf(s.SubmissionId).AsNoTracking().ToListAsync());

    private async Task<SubmissionDto> ToDtoAsync(StorySubmission s, IEnumerable<MediaFile> files)
    {
        DuplicateCheckResult dup;
        if (s.Status == SubmissionStatus.Published || s.OriginalUrl.Length == 0) dup = new DuplicateCheckResult(false, false, null, s.NormalizedUrl, []);
        else
        {
            try { dup = await stories.CheckDuplicateAsync(s.OriginalUrl); }
            catch (AppValidationException) { dup = new DuplicateCheckResult(false, false, null, s.NormalizedUrl, []); }
        }
        return new SubmissionDto(s.SubmissionId, s.OriginalUrl, UrlNormalizer.HostOf(s.OriginalUrl), s.SuggestedHeadline, s.ContributorName,
            s.AllowNameDisplay, s.Comments, s.Status, s.AdminNotes, s.EditedHeadline, s.NewsSource, s.CategoryId, s.CountyId, s.CityId,
            s.ReviewedBy, s.ReviewedDate, s.StoryId, s.CreatedDate, dup,
            files.Select(m => new SubmissionAttachmentDto(m.MediaFileId, m.OriginalFileName, m.ContentType.StartsWith("image/"), m.SizeBytes, m.Width, m.Height,
                $"/api/admin/submissions/{s.SubmissionId}/attachments/{m.MediaFileId}")).ToList());
    }

    // ---------------- Attachments (private to the Wire Room) ----------------
    private IQueryable<MediaFile> FilesOf(int submissionId)
    {
        var purpose = MediaFile.SubmissionPurpose(submissionId);
        return db.MediaFiles.Where(m => m.Purpose == purpose && !m.IsDeleted).OrderBy(m => m.MediaFileId);
    }

    private async Task<MediaFile> FileAsync(int submissionId, int fileId) =>
        await FilesOf(submissionId).FirstOrDefaultAsync(m => m.MediaFileId == fileId) ?? throw new NotFoundException("Attachment not found.");

    private Stream Open(MediaFile m) => storage.OpenRead(m.SiteId, m.StoredFileName) ?? throw new NotFoundException("The attached file is missing.");

    public async Task<(Stream Stream, string ContentType, string FileName, bool IsImage)> OpenAttachmentAsync(int submissionId, int fileId)
    {
        var m = await FileAsync(submissionId, fileId);
        return (Open(m), m.ContentType, m.OriginalFileName, m.ContentType.StartsWith("image/"));
    }

    /// <summary>Makes a public copy of a reader's photo so it can be printed with a story. The original stays private.</summary>
    public async Task<MediaFileDto> CopyPhotoAsync(int submissionId, int fileId, CancellationToken ct)
    {
        var m = await FileAsync(submissionId, fileId);
        await using var stream = Open(m);
        return await media.UploadAsync(stream, m.SizeBytes, m.OriginalFileName, "story", ct);
    }

    public async Task DeleteAttachmentAsync(int submissionId, int fileId)
    {
        var m = await FileAsync(submissionId, fileId);
        m.IsDeleted = true;
        m.DeletedDate = DateTime.UtcNow;
        audit.Log("DeleteAttachment", "StorySubmission", submissionId, m.OriginalFileName);
        await db.SaveChangesAsync();
        storage.Delete(m.SiteId, m.StoredFileName);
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
