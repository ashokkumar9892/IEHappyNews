using IEHappyNews.Core;
using IEHappyNews.Core.Dtos;
using IEHappyNews.Core.Entities;
using IEHappyNews.Core.Utilities;
using IEHappyNews.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace IEHappyNews.Infrastructure.Services;

public class SettingsService(AppDbContext db, ITenantContext tenant, ICurrentUser user, AuditService audit, PublicContentService content, SiteTimeService time)
{
    public static readonly string[] MastheadFonts = ["UnifrakturMaguntia", "Old Standard TT", "Playfair Display", "Libre Baskerville"];
    public static readonly string[] BodyFonts = ["Libre Baskerville", "EB Garamond", "Old Standard TT", "Georgia", "Playfair Display"];

    public async Task<SiteSettingsDto> GetAsync()
    {
        var s = await db.SiteSettings.AsNoTracking().FirstOrDefaultAsync() ?? throw new NotFoundException("Settings not found.");
        var siteId = tenant.RequireSiteId();
        var domains = await db.SiteDomains.AsNoTracking().Where(d => d.SiteId == siteId).OrderByDescending(d => d.IsPrimary).Select(d => d.Hostname).ToListAsync();
        return ToDto(s, domains);
    }

    private static SiteSettingsDto ToDto(SiteSettings s, IReadOnlyList<string> domains) => new(
        s.SiteId, s.WebsiteName, s.DomainName, s.MastheadText, s.LogoPath, s.Tagline, s.Subtitle, s.GeographicArea, s.State, s.TimeZone,
        s.TopBarRightText, s.LaunchDate, s.PrimaryColor, s.SecondaryColor, s.BackgroundColor, s.MastheadFont, s.BodyFont, s.ContactEmail,
        s.AboutUsContent, s.PrivacyPolicy, s.TermsAndConditions, s.AdvertiseContent, s.FooterContent,
        PublicContentService.ParseLinks(s.SocialMediaLinksJson), PublicContentService.ParseLinks(s.PromoLinksJson),
        s.AdFrequency, s.AutoArchiveEnabled, s.AutoArchiveDays, s.SeoTitle, s.SeoDescription, s.SeoKeywords, s.OgImagePath, domains);

    private static IReadOnlyList<LinkDto> CleanLinks(IReadOnlyList<LinkDto>? links, string field)
    {
        var result = new List<LinkDto>();
        foreach (var l in links ?? [])
        {
            var label = TextHelpers.CleanText(l.Label, 80);
            if (label is null && string.IsNullOrWhiteSpace(l.Url)) continue;
            if (label is null) throw new AppValidationException(field, "Every link needs a label.");
            if (!UrlNormalizer.TryValidatePublicUrl(l.Url, out var u, out var err)) throw new AppValidationException(field, $"{label}: {err}");
            result.Add(new LinkDto(label, u!.AbsoluteUri, TextHelpers.CleanText(l.Description, 200)));
        }
        if (result.Count > 12) throw new AppValidationException(field, "At most 12 links are allowed.");
        return result;
    }

    public async Task<SiteSettingsDto> UpdateAsync(SiteSettingsDto r)
    {
        var s = await db.SiteSettings.FirstOrDefaultAsync() ?? throw new NotFoundException("Settings not found.");
        foreach (var (value, field) in new[] { (r.PrimaryColor, "primaryColor"), (r.SecondaryColor, "secondaryColor"), (r.BackgroundColor, "backgroundColor") })
            if (!TextHelpers.IsHexColor(value)) throw new AppValidationException(field, "Colors must look like #1C1B18.");
        if (!MastheadFonts.Contains(r.MastheadFont)) throw new AppValidationException("mastheadFont", "Choose one of the available masthead fonts.");
        if (!BodyFonts.Contains(r.BodyFont)) throw new AppValidationException("bodyFont", "Choose one of the available body fonts.");
        try { TimeZoneInfo.FindSystemTimeZoneById(r.TimeZone); }
        catch { throw new AppValidationException("timeZone", "Unknown time zone. Use an IANA name such as America/Los_Angeles."); }
        if (r.AutoArchiveDays is < 1 or > 365) throw new AppValidationException("autoArchiveDays", "Choose between 1 and 365 days.");
        if (r.AdFrequency is < 0 or > 50) throw new AppValidationException("adFrequency", "Choose between 0 and 50.");
        var email = TextHelpers.CleanRequired(r.ContactEmail, 254, "contactEmail", "Contact email");
        if (!email.Contains('@') || email.Contains(' ')) throw new AppValidationException("contactEmail", "Enter a valid email address.");

        s.WebsiteName = TextHelpers.CleanRequired(r.WebsiteName, 150, "websiteName", "Website name");
        s.DomainName = TextHelpers.CleanRequired(r.DomainName, 253, "domainName", "Domain name").ToLowerInvariant();
        s.MastheadText = TextHelpers.CleanRequired(r.MastheadText, 150, "mastheadText", "Masthead text");
        s.LogoPath = StoryService.ValidateImageUrl(r.LogoPath);
        s.Tagline = TextHelpers.CleanText(r.Tagline, 200) ?? "";
        s.Subtitle = TextHelpers.CleanText(r.Subtitle, 200) ?? "";
        s.GeographicArea = TextHelpers.CleanText(r.GeographicArea, 200) ?? "";
        s.State = TextHelpers.CleanText(r.State, 60) ?? "";
        s.TimeZone = r.TimeZone;
        s.TopBarRightText = TextHelpers.CleanText(r.TopBarRightText, 80) ?? "";
        s.LaunchDate = r.LaunchDate == default ? s.LaunchDate : r.LaunchDate.Date;
        s.PrimaryColor = r.PrimaryColor.ToUpperInvariant();
        s.SecondaryColor = r.SecondaryColor.ToUpperInvariant();
        s.BackgroundColor = r.BackgroundColor.ToUpperInvariant();
        s.MastheadFont = r.MastheadFont;
        s.BodyFont = r.BodyFont;
        s.ContactEmail = email;
        s.AboutUsContent = TextHelpers.CleanText(r.AboutUsContent, 20000) ?? "";
        s.PrivacyPolicy = TextHelpers.CleanText(r.PrivacyPolicy, 40000) ?? "";
        s.TermsAndConditions = TextHelpers.CleanText(r.TermsAndConditions, 40000) ?? "";
        s.AdvertiseContent = TextHelpers.CleanText(r.AdvertiseContent, 20000) ?? "";
        s.FooterContent = TextHelpers.CleanText(r.FooterContent, 2000) ?? "";
        s.SocialMediaLinksJson = PublicContentService.SerializeLinks(CleanLinks(r.SocialMediaLinks, "socialMediaLinks"));
        s.PromoLinksJson = PublicContentService.SerializeLinks(CleanLinks(r.PromoLinks, "promoLinks"));
        s.AdFrequency = r.AdFrequency;
        s.AutoArchiveEnabled = r.AutoArchiveEnabled;
        s.AutoArchiveDays = r.AutoArchiveDays;
        s.SeoTitle = TextHelpers.CleanText(r.SeoTitle, 200) ?? "";
        s.SeoDescription = TextHelpers.CleanText(r.SeoDescription, 400) ?? "";
        s.SeoKeywords = TextHelpers.CleanText(r.SeoKeywords, 400) ?? "";
        s.OgImagePath = StoryService.ValidateImageUrl(r.OgImagePath);
        s.ModifiedDate = DateTime.UtcNow;
        s.ModifiedBy = user.UserName;
        audit.Log("Update", "SiteSettings", s.SiteId);
        await db.SaveChangesAsync();
        content.InvalidateSite();
        time.Invalidate();
        return await GetAsync();
    }

    // ---------------- Categories ----------------
    public async Task<IReadOnlyList<CategoryDto>> CategoriesAsync() =>
        await db.Categories.AsNoTracking().OrderBy(c => c.DisplayOrder).ThenBy(c => c.Name)
            .Select(c => new CategoryDto(c.CategoryId, c.Name, c.Slug, c.DisplayOrder, c.ShowInNavigation, c.IsActive,
                db.NewsStories.Count(s => s.CategoryId == c.CategoryId && !s.IsDeleted))).ToListAsync();

    public async Task<CategoryDto> SaveCategoryAsync(int? id, CategoryUpsertRequest r)
    {
        var name = TextHelpers.CleanRequired(r.Name, 80, "name", "Name");
        var slug = TextHelpers.Slugify(string.IsNullOrWhiteSpace(r.Slug) ? name : r.Slug);
        if (slug.Length == 0) throw new AppValidationException("slug", "Enter a web-friendly name.");
        if (await db.Categories.AnyAsync(c => c.Slug == slug && c.CategoryId != id)) throw new AppValidationException("slug", "Another category already uses this web address.");
        var c = id is null ? new Category() : await db.Categories.FirstOrDefaultAsync(x => x.CategoryId == id) ?? throw new NotFoundException("Category not found.");
        c.Name = name;
        c.Slug = slug;
        c.DisplayOrder = r.DisplayOrder;
        c.ShowInNavigation = r.ShowInNavigation;
        c.IsActive = r.IsActive;
        if (id is null) db.Categories.Add(c);
        audit.Log(id is null ? "Create" : "Update", "Category", c.CategoryId, name);
        await db.SaveChangesAsync();
        content.InvalidateSite();
        return (await CategoriesAsync()).First(x => x.CategoryId == c.CategoryId);
    }

    public async Task DeleteCategoryAsync(int id)
    {
        var c = await db.Categories.FirstOrDefaultAsync(x => x.CategoryId == id) ?? throw new NotFoundException("Category not found.");
        if (await db.NewsStories.AnyAsync(s => s.CategoryId == id))
            throw new ConflictException("This category is used by stories. Deactivate it instead of deleting it.");
        db.Categories.Remove(c);
        audit.Log("Delete", "Category", id, c.Name);
        await db.SaveChangesAsync();
        content.InvalidateSite();
    }

    // ---------------- Counties & cities ----------------
    public async Task<IReadOnlyList<CountyDto>> CountiesAsync()
    {
        var counties = await db.Counties.AsNoTracking().Include(c => c.Cities).OrderBy(c => c.DisplayOrder).ThenBy(c => c.Name).ToListAsync();
        return counties.Select(c => new CountyDto(c.CountyId, c.Name, c.Slug, c.DisplayOrder, c.IsActive,
            c.Cities.OrderBy(x => x.Name).Select(x => new CityDto(x.CityId, x.CountyId, x.Name, x.IsActive)).ToList())).ToList();
    }

    public async Task<IReadOnlyList<CountyDto>> SaveCountyAsync(int? id, CountyUpsertRequest r)
    {
        var name = TextHelpers.CleanRequired(r.Name, 100, "name", "Name");
        var slug = TextHelpers.Slugify(string.IsNullOrWhiteSpace(r.Slug) ? name : r.Slug);
        if (await db.Counties.AnyAsync(c => c.Slug == slug && c.CountyId != id)) throw new AppValidationException("slug", "Another county already uses this web address.");
        var c = id is null ? new County() : await db.Counties.FirstOrDefaultAsync(x => x.CountyId == id) ?? throw new NotFoundException("County not found.");
        c.Name = name;
        c.Slug = slug;
        c.DisplayOrder = r.DisplayOrder;
        c.IsActive = r.IsActive;
        if (id is null) db.Counties.Add(c);
        audit.Log(id is null ? "Create" : "Update", "County", c.CountyId, name);
        await db.SaveChangesAsync();
        content.InvalidateSite();
        return await CountiesAsync();
    }

    public async Task<IReadOnlyList<CountyDto>> SaveCityAsync(int? id, CityUpsertRequest r)
    {
        var name = TextHelpers.CleanRequired(r.Name, 100, "name", "Name");
        if (!await db.Counties.AnyAsync(c => c.CountyId == r.CountyId)) throw new AppValidationException("countyId", "Unknown county.");
        if (await db.Cities.AnyAsync(c => c.CountyId == r.CountyId && c.Name == name && c.CityId != id)) throw new AppValidationException("name", "This city already exists in the county.");
        var c = id is null ? new City() : await db.Cities.FirstOrDefaultAsync(x => x.CityId == id) ?? throw new NotFoundException("City not found.");
        c.Name = name;
        c.CountyId = r.CountyId;
        c.IsActive = r.IsActive;
        if (id is null) db.Cities.Add(c);
        audit.Log(id is null ? "Create" : "Update", "City", c.CityId, name);
        await db.SaveChangesAsync();
        return await CountiesAsync();
    }
}
