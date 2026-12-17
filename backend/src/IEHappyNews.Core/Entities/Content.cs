namespace IEHappyNews.Core.Entities;

public class Category : ISiteOwned
{
    public int CategoryId { get; set; }
    public int SiteId { get; set; }
    public string Name { get; set; } = "";
    public string Slug { get; set; } = "";
    public int DisplayOrder { get; set; }
    /// <summary>Show in the public navigation bar.</summary>
    public bool ShowInNavigation { get; set; }
    public bool IsActive { get; set; } = true;
}

public class County : ISiteOwned
{
    public int CountyId { get; set; }
    public int SiteId { get; set; }
    public string Name { get; set; } = "";
    public string Slug { get; set; } = "";
    public int DisplayOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public List<City> Cities { get; set; } = [];
}

public class City : ISiteOwned
{
    public int CityId { get; set; }
    public int SiteId { get; set; }
    public int CountyId { get; set; }
    public string Name { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public County? County { get; set; }
}

public class NewsStory : ISiteOwned, IAuditable, ISoftDelete
{
    public int StoryId { get; set; }
    public int SiteId { get; set; }
    public string Headline { get; set; } = "";
    public string OriginalArticleUrl { get; set; } = "";
    public string NormalizedUrl { get; set; } = "";
    public string NewsSource { get; set; } = "";
    public string? ShortDescription { get; set; }
    public string? ImageUrl { get; set; }
    public string? ImageAltText { get; set; }
    public int? CategoryId { get; set; }
    public int? CountyId { get; set; }
    public int? CityId { get; set; }
    public HeadlineType HeadlineType { get; set; } = HeadlineType.Standard;
    public int ColumnSpan { get; set; } = 1;
    public HeadlineSize FontSize { get; set; } = HeadlineSize.Medium;
    public int DisplayOrder { get; set; }
    public bool IsFeatured { get; set; }
    public bool IsPublished { get; set; }
    public bool IsArchived { get; set; }
    public DateTime? ArchivedDate { get; set; }
    /// <summary>When the story goes (or went) live on our site, UTC. A future value means scheduled.</summary>
    public DateTime? PublishedDate { get; set; }
    /// <summary>Optional date of the original article, as reported by the source.</summary>
    public DateTime? ArticleDate { get; set; }
    public string? SubmittedBy { get; set; }
    public bool ShowContributorName { get; set; }
    public int? SubmissionId { get; set; }
    /// <summary>Fictional demonstration content. Never shown as real news.</summary>
    public bool IsDemo { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime? DeletedDate { get; set; }
    public DateTime CreatedDate { get; set; }
    public DateTime ModifiedDate { get; set; }
    public string? CreatedBy { get; set; }
    public string? ModifiedBy { get; set; }

    public Category? Category { get; set; }
    public County? County { get; set; }
    public City? City { get; set; }
}

/// <summary>Permanent record of every article URL ever published on a site. Unique per site.</summary>
public class PublishedUrlHistory : ISiteOwned
{
    public int PublishedUrlHistoryId { get; set; }
    public int SiteId { get; set; }
    public string NormalizedUrl { get; set; } = "";
    public string OriginalUrl { get; set; } = "";
    public int? StoryId { get; set; }
    public string? Headline { get; set; }
    public DateTime FirstPublishedDate { get; set; }
}

public class StorySubmission : ISiteOwned, IAuditable
{
    public int SubmissionId { get; set; }
    public int SiteId { get; set; }
    public string OriginalUrl { get; set; } = "";
    public string NormalizedUrl { get; set; } = "";
    public string? SuggestedHeadline { get; set; }
    public string? ContributorName { get; set; }
    public bool AllowNameDisplay { get; set; }
    public string? Comments { get; set; }
    public SubmissionStatus Status { get; set; } = SubmissionStatus.Pending;
    public string? AdminNotes { get; set; }
    // Editor working values (prefilled on conversion to a story)
    public string? EditedHeadline { get; set; }
    public string? NewsSource { get; set; }
    public int? CategoryId { get; set; }
    public int? CountyId { get; set; }
    public int? CityId { get; set; }
    public string? ReviewedBy { get; set; }
    public DateTime? ReviewedDate { get; set; }
    public int? StoryId { get; set; }
    /// <summary>Salted hash of the submitter IP (rate limiting/abuse review only). No raw IP stored.</summary>
    public string? SubmitterHash { get; set; }
    public DateTime CreatedDate { get; set; }
    public DateTime ModifiedDate { get; set; }
}

public class Advertisement : ISiteOwned, IAuditable, ISoftDelete
{
    public int AdvertisementId { get; set; }
    public int SiteId { get; set; }
    public string AdvertisementName { get; set; } = "";
    public string AdvertiserName { get; set; } = "";
    public AdTemplate Template { get; set; } = AdTemplate.Classic;
    public string? ImagePath { get; set; }
    public string? AlternativeText { get; set; }
    public string? Headline { get; set; }
    public string? Subheadline { get; set; }
    public string? BodyText { get; set; }
    public string? CallToAction { get; set; }
    public string? DisplayUrl { get; set; }
    public string DestinationUrl { get; set; } = "";
    public DateTime? StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public int DisplayOrder { get; set; }
    public int ColumnSpan { get; set; } = 1;
    public bool IsActive { get; set; } = true;
    public bool IsDeleted { get; set; }
    public DateTime? DeletedDate { get; set; }
    public DateTime CreatedDate { get; set; }
    public DateTime ModifiedDate { get; set; }
    public string? CreatedBy { get; set; }
    public string? ModifiedBy { get; set; }
}

public class HomepageLayout : ISiteOwned
{
    public int HomepageLayoutId { get; set; }
    public int SiteId { get; set; }
    public LayoutStatus Status { get; set; }
    public DateTime ModifiedDate { get; set; }
    public string? ModifiedBy { get; set; }
    public DateTime? PublishedDate { get; set; }
    public string? PublishedBy { get; set; }
    public List<HomepageLayoutSection> Sections { get; set; } = [];
}

public class HomepageLayoutSection
{
    public int HomepageLayoutSectionId { get; set; }
    public int HomepageLayoutId { get; set; }
    public int Position { get; set; }
    public SectionType SectionType { get; set; }
    public List<HomepageLayoutItem> Items { get; set; } = [];
}

public class HomepageLayoutItem
{
    public int HomepageLayoutItemId { get; set; }
    public int HomepageLayoutSectionId { get; set; }
    /// <summary>Which slot (column stack) of the section, 0-based.</summary>
    public int SlotIndex { get; set; }
    /// <summary>Order inside the slot, 0-based.</summary>
    public int Position { get; set; }
    public LayoutItemType ItemType { get; set; }
    public int? StoryId { get; set; }
    public int? AdvertisementId { get; set; }
    public HeadlineSize? FontSize { get; set; }
    public NewsStory? Story { get; set; }
    public Advertisement? Advertisement { get; set; }
}
