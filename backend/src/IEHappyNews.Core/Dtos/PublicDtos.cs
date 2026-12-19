using IEHappyNews.Core.Entities;

namespace IEHappyNews.Core.Dtos;

public record LinkDto(string Label, string Url, string? Description = null);
public record NavItemDto(string Name, string Slug);

public record SeoDto(string Title, string Description, string Keywords, string? OgImage);

public record PublicSiteDto(
    string WebsiteName,
    string MastheadText,
    string Tagline,
    string Subtitle,
    string GeographicArea,
    string State,
    string TopBarRightText,
    string EditionDate,
    string EditionDateIso,
    string VolumeLabel,
    string PrimaryColor,
    string SecondaryColor,
    string BackgroundColor,
    string MastheadFont,
    string BodyFont,
    string? LogoPath,
    string ContactEmail,
    string FooterContent,
    IReadOnlyList<LinkDto> SocialLinks,
    IReadOnlyList<LinkDto> PromoLinks,
    IReadOnlyList<NavItemDto> NavCategories,
    IReadOnlyList<NavItemDto> Categories,
    IReadOnlyList<NavItemDto> Counties,
    SeoDto Seo,
    string CanonicalBaseUrl,
    bool HasDemoContent);

public record PublicPageDto(string Slug, string Title, IReadOnlyList<string> Paragraphs);

public record PublicStoryDto(
    int Id,
    string Headline,
    string Link,
    string Source,
    string? Description,
    string? ImageUrl,
    string? ImageAlt,
    string? Category,
    string? CategorySlug,
    string? County,
    string? City,
    DateTime? PublishedDate,
    DateTime? ArticleDate,
    string? SubmittedBy,
    HeadlineType HeadlineType,
    HeadlineSize Size,
    bool IsDemo);

public record PublicAdDto(
    int Id,
    AdTemplate Template,
    string Advertiser,
    string? Headline,
    string? Subheadline,
    string? Body,
    string? CallToAction,
    string? DisplayUrl,
    string? ImageUrl,
    string? AltText,
    string Link,
    int ColumnSpan);

public record HomepageItemDto(LayoutItemType Kind, HeadlineSize Size, PublicStoryDto? Story, PublicAdDto? Ad);
public record HomepageSlotDto(int Span, IReadOnlyList<HomepageItemDto> Items);
public record HomepageSectionDto(SectionType Type, IReadOnlyList<HomepageSlotDto> Slots);
public record HomepageDto(IReadOnlyList<HomepageSectionDto> Sections, IReadOnlyList<PublicStoryDto> Briefs, bool IsPreview);

public record FeedItemDto(LayoutItemType Kind, PublicStoryDto? Story, PublicAdDto? Ad);
public record StoryFeedDto(string Title, string? Subtitle, IReadOnlyList<FeedItemDto> Items, int Page, int PageSize, int TotalStories);

public record BackIssueGroupDto(string Date, string Label, IReadOnlyList<PublicStoryDto> Stories);
public record BackIssuesDto(IReadOnlyList<BackIssueGroupDto> Groups, int Page, int PageSize, int TotalStories, IReadOnlyList<int> Years);

public record SubmissionTokenDto(string Token);

public record PublicSubmissionRequest(
    string? Url,
    string? SuggestedHeadline,
    string? ContributorName,
    string? Comments,
    bool AllowNameDisplay,
    string? Website,      // honeypot — must stay empty
    string? FormToken);

/// <summary>A file sent with a submission. It is only opened after the spam checks have passed.</summary>
public record SubmittedFile(string? FileName, long Length, Func<Stream> OpenRead);

public record PublicSubmissionResult(bool Accepted, string Message);

public record PageViewRequest(string? Path, string? Referrer);
public record ImpressionRequest(IReadOnlyList<int>? AdvertisementIds, string? Path);
