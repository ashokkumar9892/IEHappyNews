namespace IEHappyNews.Core.Entities;

/// <summary>Editorial priority of a headline. Drives default placement and width.</summary>
public enum HeadlineType
{
    Lead = 1,       // full-width lead headline (3 columns)
    Featured = 2,   // two-column featured headline
    Standard = 3    // single-column standard headline
}

public enum HeadlineSize
{
    Small = 1,
    Medium = 2,
    Large = 3,
    ExtraLarge = 4
}

public enum SubmissionStatus
{
    Pending = 1,
    Approved = 2,
    Rejected = 3,
    Spam = 4,
    Published = 5
}

public enum LayoutStatus
{
    Draft = 1,
    Published = 2
}

/// <summary>
/// A homepage section is a horizontal band of the newspaper page.
/// Each section type defines a fixed set of slots (column stacks).
/// </summary>
public enum SectionType
{
    Full = 1,          // one slot spanning all three columns
    WideLeft = 2,      // 2-column slot + 1-column slot
    WideRight = 3,     // 1-column slot + 2-column slot
    ThreeColumns = 4   // three 1-column slots
}

public enum LayoutItemType
{
    Story = 1,
    Advertisement = 2
}

/// <summary>Visual template for an advertisement. Image uses an uploaded picture; the rest are HTML/CSS vintage designs.</summary>
public enum AdTemplate
{
    Image = 0,
    Radio = 1,
    Bargain = 2,
    Savings = 3,
    Classic = 4,
    Coupon = 5,
    Announcement = 6
}

public static class SiteRoles
{
    /// <summary>Full control of one website, including users and settings.</summary>
    public const string Admin = "Admin";
    /// <summary>Manages stories, ads, layout and submissions.</summary>
    public const string Editor = "Editor";

    public static readonly string[] All = [Admin, Editor];
}

public static class SectionSlots
{
    /// <summary>Column span of each slot for a section type.</summary>
    public static int[] SpansFor(SectionType type) => type switch
    {
        SectionType.Full => [3],
        SectionType.WideLeft => [2, 1],
        SectionType.WideRight => [1, 2],
        SectionType.ThreeColumns => [1, 1, 1],
        _ => [3]
    };
}
