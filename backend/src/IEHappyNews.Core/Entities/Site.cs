using Microsoft.AspNetCore.Identity;

namespace IEHappyNews.Core.Entities;

/// <summary>A website (tenant) running on the shared framework, e.g. IE Happy News.</summary>
public class Site : IAuditable
{
    public int SiteId { get; set; }
    public string Name { get; set; } = "";
    /// <summary>Short unique key, e.g. "iehappynews".</summary>
    public string SiteKey { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public DateTime CreatedDate { get; set; }
    public DateTime ModifiedDate { get; set; }

    public SiteSettings? Settings { get; set; }
    public List<SiteDomain> Domains { get; set; } = [];
}

/// <summary>Approved hostname → site mapping. The only way a request is associated with a site.</summary>
public class SiteDomain
{
    public int SiteDomainId { get; set; }
    public int SiteId { get; set; }
    /// <summary>Lower-case host without port, e.g. "iehappynews.com".</summary>
    public string Hostname { get; set; } = "";
    public bool IsPrimary { get; set; }
    public DateTime CreatedDate { get; set; }
    public Site? Site { get; set; }
}

public class SiteSettings : ISiteOwned
{
    public int SiteId { get; set; }

    // Identity
    public string WebsiteName { get; set; } = "";
    public string DomainName { get; set; } = "";
    public string MastheadText { get; set; } = "";
    public string? LogoPath { get; set; }
    public string Tagline { get; set; } = "";
    public string Subtitle { get; set; } = "";
    public string GeographicArea { get; set; } = "";
    public string State { get; set; } = "";
    public string TimeZone { get; set; } = "America/Los_Angeles";
    public string TopBarRightText { get; set; } = "FREE ONLINE EDITION";
    public DateTime LaunchDate { get; set; }

    // Branding
    public string PrimaryColor { get; set; } = "#1C1B18";
    public string SecondaryColor { get; set; } = "#812D25";
    public string BackgroundColor { get; set; } = "#F5F0E3";
    public string MastheadFont { get; set; } = "UnifrakturMaguntia";
    public string BodyFont { get; set; } = "Libre Baskerville";

    // Content (plain text; blank lines separate paragraphs, rendered safely)
    public string ContactEmail { get; set; } = "";
    public string AboutUsContent { get; set; } = "";
    public string PrivacyPolicy { get; set; } = "";
    public string TermsAndConditions { get; set; } = "";
    public string AdvertiseContent { get; set; } = "";
    public string FooterContent { get; set; } = "";
    /// <summary>JSON array of {label,url}.</summary>
    public string SocialMediaLinksJson { get; set; } = "[]";
    /// <summary>JSON array of {label,url,description} — sister websites promoted in the footer.</summary>
    public string PromoLinksJson { get; set; } = "[]";

    // Advertising
    /// <summary>On section and archive pages, show one advertisement after every N stories (0 = never).</summary>
    public int AdFrequency { get; set; } = 6;

    // Archive
    public bool AutoArchiveEnabled { get; set; }
    public int AutoArchiveDays { get; set; } = 7;

    // SEO
    public string SeoTitle { get; set; } = "";
    public string SeoDescription { get; set; } = "";
    public string SeoKeywords { get; set; } = "";
    public string? OgImagePath { get; set; }

    public bool IsActive { get; set; } = true;
    public DateTime ModifiedDate { get; set; }
    public string? ModifiedBy { get; set; }

    public Site? Site { get; set; }
}

public class ApplicationUser : IdentityUser
{
    public string DisplayName { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public DateTime CreatedDate { get; set; }
    public DateTime? LastLoginDate { get; set; }
    public List<UserSite> Sites { get; set; } = [];
}

/// <summary>Grants a user access to one website with a role (Admin or Editor).</summary>
public class UserSite : ISiteOwned
{
    public string UserId { get; set; } = "";
    public int SiteId { get; set; }
    public string Role { get; set; } = SiteRoles.Editor;
    public DateTime CreatedDate { get; set; }
    public ApplicationUser? User { get; set; }
    public Site? Site { get; set; }
}
