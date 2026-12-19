using IEHappyNews.Core;
using IEHappyNews.Core.Dtos;
using IEHappyNews.Core.Entities;
using IEHappyNews.Core.Utilities;
using IEHappyNews.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace IEHappyNews.Infrastructure.Services;

public class AdvertisementService(AppDbContext db, ICurrentUser user, AuditService audit, LayoutService layout)
{
    public async Task<IReadOnlyList<AdvertisementDto>> ListAsync(bool includeDeleted = false)
    {
        var now = DateTime.UtcNow;
        var rows = await db.Advertisements.AsNoTracking()
            .Where(a => includeDeleted || !a.IsDeleted)
            .OrderBy(a => a.DisplayOrder).ThenBy(a => a.AdvertisementName)
            .Select(a => new
            {
                Ad = a,
                Impressions = db.AdvertisementImpressions.LongCount(i => i.AdvertisementId == a.AdvertisementId && i.IsValid),
                Clicks = db.AdvertisementClicks.LongCount(c => c.AdvertisementId == a.AdvertisementId && c.IsValid)
            }).ToListAsync();
        var onHome = await layout.AdIdsOnHomepageAsync();
        return rows.Select(r => ToDto(r.Ad, now, onHome.Contains(r.Ad.AdvertisementId), r.Impressions, r.Clicks)).ToList();
    }

    public async Task<AdvertisementDto> GetAsync(int id)
    {
        var a = await db.Advertisements.AsNoTracking().FirstOrDefaultAsync(x => x.AdvertisementId == id && !x.IsDeleted) ?? throw new NotFoundException("Advertisement not found.");
        var impressions = await db.AdvertisementImpressions.LongCountAsync(i => i.AdvertisementId == id && i.IsValid);
        var clicks = await db.AdvertisementClicks.LongCountAsync(c => c.AdvertisementId == id && c.IsValid);
        var onHome = await layout.AdIdsOnHomepageAsync();
        return ToDto(a, DateTime.UtcNow, onHome.Contains(id), impressions, clicks);
    }

    private static AdvertisementDto ToDto(Advertisement a, DateTime now, bool onHome, long impressions, long clicks) => new(
        a.AdvertisementId, a.AdvertisementName, a.AdvertiserName, a.Template, a.ImagePath, a.AlternativeText, a.Headline, a.Subheadline,
        a.BodyText, a.CallToAction, a.DisplayUrl, a.DestinationUrl, a.StartDate, a.EndDate, a.DisplayOrder, a.ColumnSpan, a.IsActive,
        Visibility.IsRunning(a, now), Visibility.AdStatus(a, now), onHome, impressions, clicks,
        impressions == 0 ? 0 : Math.Round(clicks * 100m / impressions, 2), a.CreatedDate, a.ModifiedDate);

    private async Task ApplyAsync(Advertisement a, AdvertisementUpsertRequest r)
    {
        a.AdvertisementName = TextHelpers.CleanRequired(r.AdvertisementName, 150, "advertisementName", "Advertisement name");
        a.AdvertiserName = TextHelpers.CleanRequired(r.AdvertiserName, 150, "advertiserName", "Advertiser name");
        if (!Enum.IsDefined(r.Template)) throw new AppValidationException("template", "Choose an advertisement style.");
        a.Template = r.Template;
        a.Headline = TextHelpers.CleanText(r.Headline, 150);
        a.Subheadline = TextHelpers.CleanText(r.Subheadline, 200);
        a.BodyText = TextHelpers.CleanText(r.BodyText, 600);
        a.CallToAction = TextHelpers.CleanText(r.CallToAction, 100);
        a.DisplayUrl = TextHelpers.CleanText(r.DisplayUrl, 100);
        a.AlternativeText = TextHelpers.CleanText(r.AlternativeText, 300);

        if (!UrlNormalizer.TryValidatePublicUrl(r.DestinationUrl, out var dest, out var err))
            throw new AppValidationException("destinationUrl", err);
        a.DestinationUrl = dest!.AbsoluteUri;

        var image = TextHelpers.CleanText(r.ImagePath, 500);
        if (image != null)
        {
            if (!image.StartsWith("/media/", StringComparison.Ordinal))
                throw new AppValidationException("imagePath", "Upload the advertisement image using the upload button.");
            var stored = image["/media/".Length..];
            if (!await db.MediaFiles.AnyAsync(m => m.StoredFileName == stored && !m.IsDeleted))
                throw new AppValidationException("imagePath", "The uploaded image could not be found.");
        }
        a.ImagePath = image;
        if (a.Template == AdTemplate.Image && a.ImagePath is null)
            throw new AppValidationException("imagePath", "An image advertisement needs an uploaded image.");
        if (a.Template != AdTemplate.Image && a.Headline is null && a.ImagePath is null)
            throw new AppValidationException("headline", "Enter a headline for the advertisement.");

        var start = r.StartDate?.ToUniversalTime();
        var end = r.EndDate?.ToUniversalTime();
        if (start != null && end != null && end <= start) throw new AppValidationException("endDate", "The end date must be after the start date.");
        a.StartDate = start;
        a.EndDate = end;
        a.DisplayOrder = r.DisplayOrder;
        a.ColumnSpan = Math.Clamp(r.ColumnSpan, 1, 3);
        a.IsActive = r.IsActive;
        a.ModifiedBy = user.UserName;
    }

    public async Task<AdvertisementDto> CreateAsync(AdvertisementUpsertRequest r)
    {
        var a = new Advertisement { CreatedBy = user.UserName };
        await ApplyAsync(a, r);
        db.Advertisements.Add(a);
        await db.SaveChangesAsync();
        audit.Log("Create", "Advertisement", a.AdvertisementId, a.AdvertisementName);
        await db.SaveChangesAsync();
        if (r.AddToHomepage) await layout.PlaceAdEverywhereAsync(a);
        return await GetAsync(a.AdvertisementId);
    }

    public async Task<AdvertisementDto> UpdateAsync(int id, AdvertisementUpsertRequest r)
    {
        var a = await db.Advertisements.FirstOrDefaultAsync(x => x.AdvertisementId == id && !x.IsDeleted) ?? throw new NotFoundException("Advertisement not found.");
        await ApplyAsync(a, r);
        audit.Log("Update", "Advertisement", id, a.AdvertisementName);
        await db.SaveChangesAsync();
        return await GetAsync(id);
    }

    public async Task<AdvertisementDto> SetActiveAsync(int id, bool active)
    {
        var a = await db.Advertisements.FirstOrDefaultAsync(x => x.AdvertisementId == id && !x.IsDeleted) ?? throw new NotFoundException("Advertisement not found.");
        a.IsActive = active;
        a.ModifiedBy = user.UserName;
        audit.Log(active ? "Activate" : "Deactivate", "Advertisement", id, a.AdvertisementName);
        await db.SaveChangesAsync();
        return await GetAsync(id);
    }

    public async Task DeleteAsync(int id)
    {
        var a = await db.Advertisements.FirstOrDefaultAsync(x => x.AdvertisementId == id && !x.IsDeleted) ?? throw new NotFoundException("Advertisement not found.");
        a.IsDeleted = true;
        a.DeletedDate = DateTime.UtcNow;
        a.IsActive = false;
        audit.Log("Delete", "Advertisement", id, a.AdvertisementName);
        await db.SaveChangesAsync();
        await layout.RemoveAdEverywhereAsync(id);
    }

    public async Task<PublicAdDto> PreviewAsync(int id)
    {
        var a = await db.Advertisements.AsNoTracking().FirstOrDefaultAsync(x => x.AdvertisementId == id && !x.IsDeleted) ?? throw new NotFoundException("Advertisement not found.");
        return Mapping.ToPublic(a);
    }
}

/// <summary>Validated image uploads. Files are stored outside the web root under server-generated names and served as images only.</summary>
public class MediaService(AppDbContext db, IFileStorage storage, ICurrentUser user, AuditService audit)
{
    public const long MaxBytes = 3 * 1024 * 1024;
    public const int MinDimension = 40;
    public const int MaxDimension = 6000;

    public async Task<MediaFileDto> UploadAsync(Stream content, long length, string? originalName, string? purpose, CancellationToken ct)
    {
        if (length <= 0) throw new AppValidationException("file", "The file is empty.");
        if (length > MaxBytes) throw new AppValidationException("file", "Images must be 3 MB or smaller.");

        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, ct);
        if (buffer.Length > MaxBytes) throw new AppValidationException("file", "Images must be 3 MB or smaller.");
        var info = ImageInspector.Inspect(buffer.GetBuffer().AsSpan(0, (int)buffer.Length))
                   ?? throw new AppValidationException("file", "Only real JPG, PNG or WEBP images can be uploaded.");
        if (info.Width < MinDimension || info.Height < MinDimension)
            throw new AppValidationException("file", $"The image is too small ({info.Width}×{info.Height}). Use at least {MinDimension}×{MinDimension} pixels.");
        if (info.Width > MaxDimension || info.Height > MaxDimension)
            throw new AppValidationException("file", $"The image is too large ({info.Width}×{info.Height}). The maximum is {MaxDimension}×{MaxDimension} pixels.");

        var stored = Guid.NewGuid().ToString("N") + info.Extension;
        var media = new MediaFile
        {
            StoredFileName = stored,
            OriginalFileName = SafeName(originalName),
            ContentType = info.ContentType,
            SizeBytes = buffer.Length,
            Width = info.Width,
            Height = info.Height,
            Purpose = TextHelpers.CleanText(purpose, 40),
            CreatedBy = user.UserName,
            CreatedDate = DateTime.UtcNow
        };
        db.MediaFiles.Add(media);
        await db.SaveChangesAsync(ct);
        buffer.Position = 0;
        await storage.SaveAsync(media.SiteId, stored, buffer, ct);
        audit.Log("Upload", "MediaFile", media.MediaFileId, media.OriginalFileName);
        await db.SaveChangesAsync(ct);
        return ToDto(media);
    }

    internal static string SafeName(string? name)
    {
        var n = Path.GetFileName(name ?? "image");
        n = new string(n.Where(c => char.IsLetterOrDigit(c) || c is '.' or '-' or '_' or ' ').ToArray());
        return n.Length == 0 ? "image" : n.Length > 200 ? n[..200] : n;
    }

    public static MediaFileDto ToDto(MediaFile m) =>
        new(m.MediaFileId, m.PublicPath, m.OriginalFileName, m.ContentType, m.SizeBytes, m.Width, m.Height, m.CreatedDate);

    public async Task<IReadOnlyList<MediaFileDto>> ListAsync() =>
        (await db.MediaFiles.AsNoTracking().Where(m => !m.IsDeleted && (m.Purpose == null || !m.Purpose.StartsWith(MediaFile.SubmissionPurposePrefix))).OrderByDescending(m => m.CreatedDate).Take(200).ToListAsync())
        .Select(ToDto).ToList();

    /// <summary>Opens a public media file for the current site only. Readers' attachments are private and are never found here.</summary>
    public async Task<(Stream Stream, string ContentType)?> OpenAsync(string storedFileName)
    {
        if (storedFileName.Length > 100 || storedFileName.Contains('/') || storedFileName.Contains('\\') || storedFileName.Contains("..")) return null;
        var m = await db.MediaFiles.AsNoTracking().FirstOrDefaultAsync(x => x.StoredFileName == storedFileName && !x.IsDeleted
            && (x.Purpose == null || !x.Purpose.StartsWith(MediaFile.SubmissionPurposePrefix)));
        if (m is null) return null;
        var stream = storage.OpenRead(m.SiteId, m.StoredFileName);
        return stream is null ? null : (stream, m.ContentType);
    }
}

public class LocalFileStorage(string rootPath) : IFileStorage
{
    private string SiteDir(int siteId)
    {
        var dir = Path.Combine(rootPath, siteId.ToString(System.Globalization.CultureInfo.InvariantCulture));
        Directory.CreateDirectory(dir);
        return dir;
    }

    private static string Safe(string name) =>
        Path.GetFileName(name) == name && !name.Contains("..") ? name : throw new InvalidOperationException("Invalid file name.");

    public async Task SaveAsync(int siteId, string storedFileName, Stream content, CancellationToken ct)
    {
        var path = Path.Combine(SiteDir(siteId), Safe(storedFileName));
        await using var fs = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        await content.CopyToAsync(fs, ct);
    }

    public Stream? OpenRead(int siteId, string storedFileName)
    {
        var path = Path.Combine(SiteDir(siteId), Safe(storedFileName));
        return File.Exists(path) ? new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read) : null;
    }

    public void Delete(int siteId, string storedFileName)
    {
        var path = Path.Combine(SiteDir(siteId), Safe(storedFileName));
        if (File.Exists(path)) File.Delete(path);
    }
}
