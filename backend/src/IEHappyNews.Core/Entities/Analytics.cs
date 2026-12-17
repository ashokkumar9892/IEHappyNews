namespace IEHappyNews.Core.Entities;

/// <summary>
/// Common shape of analytics events. VisitorHash is a salted, daily-rotating hash —
/// raw IP addresses are never stored. LocalDate is the date in the site's time zone (for fast grouping).
/// </summary>
public abstract class AnalyticsEvent : ISiteOwned
{
    public long Id { get; set; }
    public int SiteId { get; set; }
    public string VisitorHash { get; set; } = "";
    public DateTime OccurredAt { get; set; }
    public DateOnly LocalDate { get; set; }
    public bool IsBot { get; set; }
    /// <summary>False when filtered as invalid traffic (bots, rapid repeats, floods).</summary>
    public bool IsValid { get; set; } = true;
}

public class PageView : AnalyticsEvent
{
    public string Path { get; set; } = "";
    public string? ReferrerHost { get; set; }
    public string? DeviceType { get; set; }
}

public class StoryClick : AnalyticsEvent
{
    public int StoryId { get; set; }
    public string? ReferrerPath { get; set; }
}

public class AdvertisementClick : AnalyticsEvent
{
    public int AdvertisementId { get; set; }
    public string? ReferrerPath { get; set; }
}

public class AdvertisementImpression : AnalyticsEvent
{
    public int AdvertisementId { get; set; }
    public string? Path { get; set; }
}
