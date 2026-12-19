using IEHappyNews.Core.Entities;

namespace IEHappyNews.Core.Dtos;

public record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int Total);

// ---------- Auth ----------
public record LoginRequest(string? Email, string? Password, bool RememberMe);
public record SetupRequest(string? SetupToken, string? Email, string? Password, string? DisplayName);
public record SetupStatusDto(bool SetupRequired, bool PasswordResetAvailable);
public record ForgotPasswordRequest(string? Email);
public record ResetPasswordWithCodeRequest(string? Email, string? Code, string? NewPassword);
public record CurrentUserDto(string UserId, string Email, string DisplayName, string Role, string SiteName, int SiteId);
public record ChangePasswordRequest(string? CurrentPassword, string? NewPassword);

// ---------- Stories ----------
public enum StoryStatusFilter { All, Published, Draft, Scheduled, Archived, Deleted }

public record StoryQuery(
    string? Search = null,
    StoryStatusFilter Status = StoryStatusFilter.All,
    int? CategoryId = null,
    int? CountyId = null,
    bool? Featured = null,
    int Page = 1,
    int PageSize = 25);

public record StoryListItemDto(
    int StoryId,
    string Headline,
    string NewsSource,
    string OriginalArticleUrl,
    string? Category,
    string? County,
    string? City,
    HeadlineType HeadlineType,
    HeadlineSize FontSize,
    bool IsFeatured,
    bool IsPublished,
    bool IsArchived,
    bool IsDeleted,
    bool IsDemo,
    string Status,
    DateTime? PublishedDate,
    DateTime ModifiedDate,
    bool OnHomepage,
    int Clicks);

public record StoryDto(
    int StoryId,
    string Headline,
    string OriginalArticleUrl,
    string NormalizedUrl,
    string NewsSource,
    string? ShortDescription,
    string? ImageUrl,
    string? ImageAltText,
    int? CategoryId,
    int? CountyId,
    int? CityId,
    HeadlineType HeadlineType,
    int ColumnSpan,
    HeadlineSize FontSize,
    int DisplayOrder,
    bool IsFeatured,
    bool IsPublished,
    bool IsArchived,
    bool IsDeleted,
    bool IsDemo,
    string Status,
    DateTime? PublishedDate,
    DateTime? ArticleDate,
    string? SubmittedBy,
    bool ShowContributorName,
    int? SubmissionId,
    DateTime CreatedDate,
    DateTime ModifiedDate,
    string? CreatedBy,
    string? ModifiedBy);

public enum PublishAction { Draft, PublishNow, Schedule }

public record StoryUpsertRequest(
    string? Headline,
    string? OriginalArticleUrl,
    string? NewsSource,
    string? ShortDescription,
    string? ImageUrl,
    string? ImageAltText,
    int? CategoryId,
    int? CountyId,
    int? CityId,
    HeadlineType HeadlineType,
    HeadlineSize FontSize,
    bool IsFeatured,
    PublishAction PublishAction,
    DateTime? ScheduledDate,
    DateTime? ArticleDate,
    string? SubmittedBy,
    bool ShowContributorName,
    bool AddToHomepage = true,
    bool ConfirmDuplicate = false);

public record DuplicateMatchDto(string Kind, int? Id, string? Headline, string Status, DateTime? Date);
public record DuplicateCheckResult(bool IsDuplicate, bool IsBlocking, string? Message, string NormalizedUrl, IReadOnlyList<DuplicateMatchDto> Matches);
public record UrlCheckRequest(string? Url, int? ExcludeStoryId);

// ---------- Advertisements ----------
public record AdvertisementDto(
    int AdvertisementId,
    string AdvertisementName,
    string AdvertiserName,
    AdTemplate Template,
    string? ImagePath,
    string? AlternativeText,
    string? Headline,
    string? Subheadline,
    string? BodyText,
    string? CallToAction,
    string? DisplayUrl,
    string DestinationUrl,
    DateTime? StartDate,
    DateTime? EndDate,
    int DisplayOrder,
    int ColumnSpan,
    bool IsActive,
    bool IsCurrentlyRunning,
    string Status,
    bool OnHomepage,
    long Impressions,
    long Clicks,
    decimal ClickThroughRate,
    DateTime CreatedDate,
    DateTime ModifiedDate);

public record AdvertisementUpsertRequest(
    string? AdvertisementName,
    string? AdvertiserName,
    AdTemplate Template,
    string? ImagePath,
    string? AlternativeText,
    string? Headline,
    string? Subheadline,
    string? BodyText,
    string? CallToAction,
    string? DisplayUrl,
    string? DestinationUrl,
    DateTime? StartDate,
    DateTime? EndDate,
    int DisplayOrder,
    int ColumnSpan,
    bool IsActive,
    bool AddToHomepage = true);

public record MediaFileDto(int MediaFileId, string Url, string OriginalFileName, string ContentType, long SizeBytes, int Width, int Height, DateTime CreatedDate);

// ---------- Submissions ----------
public record SubmissionDto(
    int SubmissionId,
    string OriginalUrl,
    string SourceHost,
    string? SuggestedHeadline,
    string? ContributorName,
    bool AllowNameDisplay,
    string? Comments,
    SubmissionStatus Status,
    string? AdminNotes,
    string? EditedHeadline,
    string? NewsSource,
    int? CategoryId,
    int? CountyId,
    int? CityId,
    string? ReviewedBy,
    DateTime? ReviewedDate,
    int? StoryId,
    DateTime CreatedDate,
    DuplicateCheckResult Duplicate,
    IReadOnlyList<SubmissionAttachmentDto> Attachments);

/// <summary>A private file sent in by a reader. Url works only for signed-in editors.</summary>
public record SubmissionAttachmentDto(int Id, string FileName, bool IsImage, long SizeBytes, int Width, int Height, string Url);

public record SubmissionUpdateRequest(
    string? EditedHeadline,
    string? NewsSource,
    int? CategoryId,
    int? CountyId,
    int? CityId,
    string? AdminNotes);

public record SubmissionStatusRequest(SubmissionStatus Status, string? AdminNotes);
public record SubmissionCountsDto(int Pending, int Approved, int Rejected, int Spam, int Published);

// ---------- Layout ----------
public record LayoutItemEditorDto(
    LayoutItemType ItemType,
    int? StoryId,
    int? AdvertisementId,
    HeadlineSize? FontSize,
    string Title,
    string? Subtitle,
    bool IsVisible,
    string? Warning,
    HeadlineSize DefaultSize);

public record LayoutSectionEditorDto(SectionType Type, IReadOnlyList<IReadOnlyList<LayoutItemEditorDto>> Slots);

public record AvailableItemDto(LayoutItemType ItemType, int Id, string Title, string? Subtitle, HeadlineType? HeadlineType, HeadlineSize DefaultSize, int ColumnSpan, bool IsVisible);

public record LayoutEditorDto(
    IReadOnlyList<LayoutSectionEditorDto> Sections,
    IReadOnlyList<AvailableItemDto> AvailableStories,
    IReadOnlyList<AvailableItemDto> AvailableAds,
    bool HasUnpublishedChanges,
    DateTime? DraftModifiedDate,
    string? DraftModifiedBy,
    DateTime? PublishedDate,
    string? PublishedBy);

public record LayoutItemSaveDto(LayoutItemType ItemType, int? StoryId, int? AdvertisementId, HeadlineSize? FontSize);
public record LayoutSectionSaveDto(SectionType Type, IReadOnlyList<IReadOnlyList<LayoutItemSaveDto>> Slots);
public record LayoutSaveRequest(IReadOnlyList<LayoutSectionSaveDto> Sections);
public record SetLeadRequest(int StoryId);

// ---------- Dashboard & analytics ----------
public record TopItemDto(int Id, string Title, string? Subtitle, long Clicks, long ValidClicks, long Impressions, decimal ClickThroughRate);
public record DailyPointDto(string Date, long PageViews, long Visitors, long StoryClicks, long AdClicks, long AdImpressions);

public record DashboardDto(
    int TotalPublishedStories,
    int TodayPublishedStories,
    int PendingSubmissions,
    int ArchivedStories,
    int ActiveAdvertisements,
    int ScheduledStories,
    int DraftStories,
    long TodayVisitors,
    long TodayPageViews,
    long TodayStoryClicks,
    long TodayAdClicks,
    long Last7DaysClicks,
    long Last30DaysClicks,
    IReadOnlyList<TopItemDto> PopularStories,
    IReadOnlyList<TopItemDto> PopularAds,
    IReadOnlyList<DailyPointDto> Last14Days,
    bool LayoutHasUnpublishedChanges,
    bool HasDemoContent);

public record AnalyticsSummaryDto(
    string From,
    string To,
    long PageViews,
    long EstimatedVisitors,
    long StoryClicksRaw,
    long StoryClicksValid,
    long AdImpressions,
    long AdClicksRaw,
    long AdClicksValid,
    decimal AdClickThroughRate,
    IReadOnlyList<DailyPointDto> Daily,
    IReadOnlyList<TopItemDto> TopStories,
    IReadOnlyList<TopItemDto> TopAds,
    IReadOnlyList<TopItemDto> TopAdvertisers,
    IReadOnlyList<TopItemDto> TopPages);

// ---------- Settings ----------
public record SiteSettingsDto(
    int SiteId,
    string WebsiteName,
    string DomainName,
    string MastheadText,
    string? LogoPath,
    string Tagline,
    string Subtitle,
    string GeographicArea,
    string State,
    string TimeZone,
    string TopBarRightText,
    DateTime LaunchDate,
    string PrimaryColor,
    string SecondaryColor,
    string BackgroundColor,
    string MastheadFont,
    string BodyFont,
    string ContactEmail,
    string AboutUsContent,
    string PrivacyPolicy,
    string TermsAndConditions,
    string AdvertiseContent,
    string FooterContent,
    IReadOnlyList<LinkDto> SocialMediaLinks,
    IReadOnlyList<LinkDto> PromoLinks,
    int AdFrequency,
    bool AutoArchiveEnabled,
    int AutoArchiveDays,
    string SeoTitle,
    string SeoDescription,
    string SeoKeywords,
    string? OgImagePath,
    IReadOnlyList<string> Domains);

public record CategoryDto(int CategoryId, string Name, string Slug, int DisplayOrder, bool ShowInNavigation, bool IsActive, int StoryCount);
public record CategoryUpsertRequest(string? Name, string? Slug, int DisplayOrder, bool ShowInNavigation, bool IsActive);
public record CityDto(int CityId, int CountyId, string Name, bool IsActive);
public record CountyDto(int CountyId, string Name, string Slug, int DisplayOrder, bool IsActive, IReadOnlyList<CityDto> Cities);
public record CountyUpsertRequest(string? Name, string? Slug, int DisplayOrder, bool IsActive);
public record CityUpsertRequest(int CountyId, string? Name, bool IsActive);

public record SiteUserDto(string UserId, string Email, string DisplayName, string Role, bool IsActive, bool IsLockedOut, DateTime? LastLoginDate, DateTime CreatedDate);
public record CreateUserRequest(string? Email, string? DisplayName, string? Password, string? Role);
public record UpdateUserRequest(string? DisplayName, string? Role, bool IsActive);

public record AuditLogDto(long AuditLogId, string? UserName, string Action, string EntityType, string? EntityId, string? Details, DateTime CreatedDate);
