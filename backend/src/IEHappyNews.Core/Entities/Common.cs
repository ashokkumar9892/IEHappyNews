namespace IEHappyNews.Core.Entities;

/// <summary>Marks an entity that belongs to exactly one website (tenant).</summary>
public interface ISiteOwned
{
    int SiteId { get; set; }
}

public interface IAuditable
{
    DateTime CreatedDate { get; set; }
    DateTime ModifiedDate { get; set; }
}

public interface ISoftDelete
{
    bool IsDeleted { get; set; }
    DateTime? DeletedDate { get; set; }
}

public class AuditLog : ISiteOwned
{
    public long AuditLogId { get; set; }
    public int SiteId { get; set; }
    public string? UserId { get; set; }
    public string? UserName { get; set; }
    public string Action { get; set; } = "";
    public string EntityType { get; set; } = "";
    public string? EntityId { get; set; }
    public string? Details { get; set; }
    public DateTime CreatedDate { get; set; }
}

public class MediaFile : ISiteOwned, ISoftDelete
{
    public int MediaFileId { get; set; }
    public int SiteId { get; set; }
    /// <summary>Server-generated file name (GUID + safe extension). Never user supplied.</summary>
    public string StoredFileName { get; set; } = "";
    public string OriginalFileName { get; set; } = "";
    public string ContentType { get; set; } = "";
    public long SizeBytes { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public string? Purpose { get; set; }
    public string? CreatedBy { get; set; }
    public DateTime CreatedDate { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime? DeletedDate { get; set; }

    public string PublicPath => "/media/" + StoredFileName;

    /// <summary>
    /// Files sent in by readers have the purpose "submission:{SubmissionId}". They are private: never served from /media
    /// or listed in the media library, only shown to signed-in editors of the site.
    /// </summary>
    public const string SubmissionPurposePrefix = "submission:";
    public static string SubmissionPurpose(int submissionId) =>
        SubmissionPurposePrefix + submissionId.ToString(System.Globalization.CultureInfo.InvariantCulture);
}
