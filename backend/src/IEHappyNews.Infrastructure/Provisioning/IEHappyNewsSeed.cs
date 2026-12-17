using IEHappyNews.Core.Dtos;
using IEHappyNews.Core.Entities;
using IEHappyNews.Core.Utilities;
using IEHappyNews.Infrastructure.Data;
using IEHappyNews.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;

namespace IEHappyNews.Infrastructure.Provisioning;

/// <summary>Initial configuration for IEHappyNews.com — the first site on the framework.</summary>
public static class IEHappyNewsSeed
{
    public static SiteProvisionRequest Profile(IEnumerable<string> extraDomains) => new()
    {
        SiteKey = "iehappynews",
        WebsiteName = "IE Happy News",
        MastheadText = "The IE Happy News",
        PrimaryDomain = "iehappynews.com",
        ExtraDomains = ["www.iehappynews.com", .. extraDomains],
        GeographicArea = "Riverside & San Bernardino Counties",
        State = "California",
        TimeZone = "America/Los_Angeles",
        Tagline = "No Bad News. No Politics. No Paywalls.",
        Subtitle = "Bringing Good News to the Inland Empire",
        ContactEmail = "editor@iehappynews.com",
        PromoLinks =
        [
            new LinkDto("KMEN129.com", "https://kmen129.com/", "Reliving the '60s — listen free, 24 hours a day"),
            new LinkDto("RADS10.com", "https://rads10.com/", "Discover great local deals"),
            new LinkDto("BypassAndSave.com", "https://bypassandsave.com/", "Why pay more?")
        ],
        Counties =
        [
            new CountyDefinition
            {
                Name = "Riverside County",
                Cities = ["Banning", "Beaumont", "Cathedral City", "Corona", "Desert Hot Springs", "Eastvale", "Hemet", "Indio", "Jurupa Valley",
                          "La Quinta", "Lake Elsinore", "Menifee", "Moreno Valley", "Murrieta", "Norco", "Palm Desert", "Palm Springs", "Perris",
                          "Rancho Mirage", "Riverside", "San Jacinto", "Temecula", "Wildomar"]
            },
            new CountyDefinition
            {
                Name = "San Bernardino County",
                Cities = ["Apple Valley", "Barstow", "Big Bear Lake", "Chino", "Chino Hills", "Colton", "Fontana", "Grand Terrace", "Hesperia",
                          "Highland", "Joshua Tree", "Lake Arrowhead", "Loma Linda", "Montclair", "Ontario", "Rancho Cucamonga", "Redlands",
                          "Rialto", "San Bernardino", "Twentynine Palms", "Upland", "Victorville", "Yucaipa", "Yucca Valley"]
            }
        ]
    };

    /// <summary>Vintage-style promotional advertisements for the client's websites. Text and links are editable in the Wire Room.</summary>
    public static List<Advertisement> PromotionalAds() =>
    [
        new()
        {
            AdvertisementName = "KMEN 129 — Remember When", AdvertiserName = "KMEN 129", Template = AdTemplate.Radio,
            Headline = "Remember When Radio Was Fun?", Subheadline = "KMEN 129 — Reliving the '60s",
            BodyText = "The hits you grew up with, the jingles you still hum, and disc jockeys who loved the music as much as you do.",
            CallToAction = "Listen Free, 24 Hours a Day", DisplayUrl = "KMEN129.com",
            DestinationUrl = "https://kmen129.com/", ColumnSpan = 1, DisplayOrder = 10, IsActive = true
        },
        new()
        {
            AdvertisementName = "KMEN 129 — Full-Width Banner", AdvertiserName = "KMEN 129", Template = AdTemplate.Announcement,
            Headline = "Tune In to the Good Old Days!", Subheadline = "Your favorite songs of the 1960s — all day, every day",
            BodyText = "Surf, Motown, the British Invasion and more, plus vintage commercials and jingles.",
            CallToAction = "Listen Free at KMEN129.com", DisplayUrl = "KMEN129.com",
            DestinationUrl = "https://kmen129.com/", ColumnSpan = 3, DisplayOrder = 11, IsActive = true
        },
        new()
        {
            AdvertisementName = "RADS10 — Great Local Deals", AdvertiserName = "RADS10", Template = AdTemplate.Bargain,
            Headline = "Discover Great Local Deals!", Subheadline = "Coupons • Specials • Savings",
            BodyText = "Restaurants, services and shops right here in the Inland Empire — all in one place.",
            CallToAction = "Browse Today's Deals", DisplayUrl = "RADS10.com",
            DestinationUrl = "https://rads10.com/", ColumnSpan = 1, DisplayOrder = 20, IsActive = true
        },
        new()
        {
            AdvertisementName = "RADS10 — Clip & Save Coupon", AdvertiserName = "RADS10", Template = AdTemplate.Coupon,
            Headline = "Clip & Save With RADS10!", Subheadline = "Local businesses. Real savings.",
            BodyText = "Find money-saving offers from neighborhood merchants before they're gone.",
            CallToAction = "Visit RADS10.com", DisplayUrl = "RADS10.com",
            DestinationUrl = "https://rads10.com/", ColumnSpan = 2, DisplayOrder = 21, IsActive = true
        },
        new()
        {
            AdvertisementName = "Bypass and Save — Why Pay More?", AdvertiserName = "BypassAndSave", Template = AdTemplate.Savings,
            Headline = "Why Pay More?", Subheadline = "Bypass the middleman and save!",
            BodyText = "Smart shoppers know a bargain when they see one.",
            CallToAction = "Start Saving Today", DisplayUrl = "BypassAndSave.com",
            DestinationUrl = "https://bypassandsave.com/", ColumnSpan = 1, DisplayOrder = 30, IsActive = true
        },
        new()
        {
            AdvertisementName = "Bypass and Save — Full-Width", AdvertiserName = "BypassAndSave", Template = AdTemplate.Announcement,
            Headline = "Why Pay More? Bypass and Save!", Subheadline = "Thrifty folks across the Inland Empire are catching on",
            BodyText = "Keep more of your hard-earned money in your pocket.",
            CallToAction = "Visit BypassAndSave.com", DisplayUrl = "BypassAndSave.com",
            DestinationUrl = "https://bypassandsave.com/", ColumnSpan = 3, DisplayOrder = 31, IsActive = true
        }
    ];

    private sealed record DemoStory(
        string Key, string Headline, string Source, string City, string Category, HeadlineType Type, HeadlineSize Size,
        double HoursAgo, string? Description = null, string? Image = null, string? SubmittedBy = null, bool Archived = false);

    private static readonly DemoStory[] Stories =
    [
        new("lead", "Riverside Neighbors Come Together to Restore Local Park", "Citrus Belt Chronicle", "Riverside", "Community", HeadlineType.Lead, HeadlineSize.ExtraLarge, 2,
            "More than two hundred volunteers spent Saturday planting trees, painting benches and rebuilding a beloved playground — turning a tired neighborhood park into the pride of the block.",
            "/demo/park.svg"),
        new("science", "Inland Empire Teen Wins National Science Competition", "Foothill Community Gazette", "Rancho Cucamonga", "Education", HeadlineType.Featured, HeadlineSize.Large, 4,
            "A 16-year-old student's invention, a low-cost water filter built from recycled materials, took first prize among hundreds of entries from across the country.",
            "/demo/science.svg"),
        new("bakery", "Local Bakery Gives Away 500 Free Meals", "Arrowhead Valley Ledger", "Fontana", "Good Deeds", HeadlineType.Featured, HeadlineSize.Large, 5,
            "The family-owned bakery opened its doors before dawn and served warm meals to anyone who came hungry — no questions asked.",
            "/demo/bakery.svg"),
        new("firefighter", "Retired Firefighter Celebrates His 100th Birthday With a Fire Truck Parade", "Valley Hometown Herald", "Hemet", "Local Heroes", HeadlineType.Featured, HeadlineSize.Large, 7,
            "Engines, neighbors and three generations of firefighters lined his street to honor a man who served the community for 34 years.",
            "/demo/birthday.svg"),
        new("teacher", "San Bernardino Teacher Honored for 30 Years of Service", "Arrowhead Valley Ledger", "San Bernardino", "Education", HeadlineType.Standard, HeadlineSize.Medium, 6,
            "Former students returned to surprise the beloved fourth-grade teacher at a school assembly."),
        new("dog", "Lost Family Dog Reunited After Six Months", "Mojave Morning Post", "Apple Valley", "Animals", HeadlineType.Standard, HeadlineSize.Medium, 8,
            "A microchip scan at a shelter 40 miles away brought Biscuit home just in time for the holidays.", "/demo/dog.svg"),
        new("shelter", "Local Students Raise Funds for Animal Shelter", "Citrus Belt Chronicle", "Corona", "Animals", HeadlineType.Standard, HeadlineSize.Medium, 9),
        new("seniors", "Community Volunteers Provide Meals for Seniors", "Citrus Belt Chronicle", "Moreno Valley", "Good Deeds", HeadlineType.Standard, HeadlineSize.Medium, 10),
        new("friends", "Childhood Friends Reunite After 50 Years", "Arrowhead Valley Ledger", "Redlands", "Heartwarming", HeadlineType.Standard, HeadlineSize.Medium, 11,
            "Two pen pals who lost touch in 1975 found each other through a church bulletin."),
        new("trails", "Volunteers Restore Desert Trails Near Joshua Tree", "High Desert Sample Star", "Joshua Tree", "Community", HeadlineType.Standard, HeadlineSize.Medium, 12),
        new("gift", "Generous Gift Opens Doors for College Students", "Coachella Sun Courier", "Palm Desert", "Education", HeadlineType.Standard, HeadlineSize.Medium, 14,
            SubmittedBy: "Dorothy M."),
        new("hats", "Temecula Grandmother Knits 1,000 Hats for Newborns", "Temescal Sample Times", "Temecula", "Heartwarming", HeadlineType.Standard, HeadlineSize.Small, 15),
        new("goat", "Escaped Goat Attends Little League Game, Refuses to Leave Dugout", "Citrus Belt Chronicle", "Norco", "Humor", HeadlineType.Standard, HeadlineSize.Medium, 16,
            "The umpire declared him the team's honorary mascot after he ate only one baseball glove."),
        new("eagles", "Big Bear Bald Eagle Pair Welcomes Two New Chicks", "Mountain Sample Echo", "Big Bear Lake", "Animals", HeadlineType.Standard, HeadlineSize.Small, 18),
        new("trees", "Chino Hills Scouts Plant 200 Trees Along Creek", "Foothill Community Gazette", "Chino Hills", "Community", HeadlineType.Standard, HeadlineSize.Small, 20),
        new("veterans", "Ontario Volunteers Give Returning Veterans a Hero's Welcome", "Foothill Community Gazette", "Ontario", "Local Heroes", HeadlineType.Standard, HeadlineSize.Medium, 22),
        new("anniversary", "Murrieta Couple Celebrates 70th Wedding Anniversary", "Temescal Sample Times", "Murrieta", "Family", HeadlineType.Standard, HeadlineSize.Small, 24),
        new("ukulele", "Palm Springs Library Launches Free Ukulele Lending Program", "Coachella Sun Courier", "Palm Springs", "Local Events", HeadlineType.Standard, HeadlineSize.Small, 26),
        new("repairs", "Victorville Students Help Veterans With Home Repairs", "Mojave Morning Post", "Victorville", "Local Heroes", HeadlineType.Standard, HeadlineSize.Medium, 27,
            "High school shop classes spent their winter break fixing porches, fences and roofs for six local veterans."),
        new("guard", "Rialto Crossing Guard Knows Every Student by Name", "Arrowhead Valley Ledger", "Rialto", "Heartwarming", HeadlineType.Standard, HeadlineSize.Medium, 29),
        new("lemonade", "Upland Lemon Festival Breaks Lemonade Stand Record", "Foothill Community Gazette", "Upland", "Local Events", HeadlineType.Standard, HeadlineSize.Small, 30),
        new("foodbank", "Indio Food Bank Volunteers Pack Record Number of Holiday Boxes", "Coachella Sun Courier", "Indio", "Good Deeds", HeadlineType.Standard, HeadlineSize.Small, 31),
        new("libraries", "Lake Elsinore Kids Build Little Free Libraries Around Town", "Temescal Sample Times", "Lake Elsinore", "Education", HeadlineType.Standard, HeadlineSize.Medium, 33),
        new("orchestra", "Redlands Orchestra Plays Pop-Up Concert at Senior Center", "Arrowhead Valley Ledger", "Redlands", "Inspirational", HeadlineType.Standard, HeadlineSize.Small, 35),
        new("shoes", "Hesperia Officer Buys Shoes for Teen Before Job Interview", "Mojave Morning Post", "Hesperia", "Local Heroes", HeadlineType.Standard, HeadlineSize.Medium, 37,
            "The teen got the job — and invited the officer to his first day."),
        new("tortoise", "Yucaipa Tortoise Celebrates 75th Birthday With Strawberry Cake", "Arrowhead Valley Ledger", "Yucaipa", "Humor", HeadlineType.Standard, HeadlineSize.Small, 40),
        new("mail", "Corona Mail Carrier Retires After 40 Years; Neighbors Throw Surprise Party", "Citrus Belt Chronicle", "Corona", "Heartwarming", HeadlineType.Standard, HeadlineSize.Medium, 44),
        new("robotics", "Menifee Robotics Team Heads to World Championship", "Temescal Sample Times", "Menifee", "Education", HeadlineType.Standard, HeadlineSize.Medium, 46),
        new("pumpkins", "Fontana Dad Turns Backyard Into Neighborhood Pumpkin Patch", "Arrowhead Valley Ledger", "Fontana", "Family", HeadlineType.Standard, HeadlineSize.Small, 50),
        new("choir", "Loma Linda Nurses Form Choir to Sing for Patients", "Arrowhead Valley Ledger", "Loma Linda", "Inspirational", HeadlineType.Standard, HeadlineSize.Small, 52, SubmittedBy: "Ray P."),
        // Older stories, already moved to Back Issues
        new("mural", "Cathedral City Mural Project Brightens Downtown", "Coachella Sun Courier", "Cathedral City", "Community", HeadlineType.Standard, HeadlineSize.Medium, 24 * 9, Archived: true),
        new("pie", "Barstow Diner Celebrates 60 Years of Pie", "Mojave Morning Post", "Barstow", "Humor", HeadlineType.Standard, HeadlineSize.Medium, 24 * 11, Archived: true),
        new("cherry", "Beaumont Cherry Festival Volunteers Honored", "Valley Hometown Herald", "Beaumont", "Local Events", HeadlineType.Standard, HeadlineSize.Medium, 24 * 13, Archived: true),
        new("bikes", "Jurupa Valley Teen Starts Free Bike Repair Clinic", "Citrus Belt Chronicle", "Jurupa Valley", "Good Deeds", HeadlineType.Standard, HeadlineSize.Medium, 24 * 16, Archived: true),
        new("stars", "Twentynine Palms Stargazers Host Free Telescope Night", "High Desert Sample Star", "Twentynine Palms", "Local Events", HeadlineType.Standard, HeadlineSize.Medium, 24 * 20, Archived: true),
        new("adoption", "Highland Family Adopts Sibling Group of Five", "Arrowhead Valley Ledger", "Highland", "Family", HeadlineType.Standard, HeadlineSize.Medium, 24 * 34, Archived: true),
    ];

    /// <summary>
    /// Fictional demonstration stories (IsDemo = true) with safe example.com links, plus a fully arranged homepage.
    /// Intended for development and client demonstrations only — remove from Settings before going live.
    /// </summary>
    public static async Task SeedDemoContentAsync(AppDbContext db)
    {
        if (await db.NewsStories.AnyAsync()) return;
        var categories = await db.Categories.ToDictionaryAsync(c => c.Name);
        var cities = await db.Cities.ToListAsync();
        var now = DateTime.UtcNow;
        var map = new Dictionary<string, NewsStory>();

        foreach (var d in Stories)
        {
            var city = cities.First(c => c.Name == d.City);
            var url = $"https://example.com/demo/{TextHelpers.Slugify(d.Headline)}";
            var published = now.AddHours(-d.HoursAgo);
            var story = new NewsStory
            {
                Headline = d.Headline,
                OriginalArticleUrl = url,
                NormalizedUrl = UrlNormalizer.Normalize(url),
                NewsSource = d.Source,
                ShortDescription = d.Description,
                ImageUrl = d.Image,
                ImageAltText = d.Image is null ? null : "Illustration for: " + d.Headline,
                CategoryId = categories[d.Category].CategoryId,
                CountyId = city.CountyId,
                CityId = city.CityId,
                HeadlineType = d.Type,
                ColumnSpan = StoryService.SpanFor(d.Type),
                FontSize = d.Size,
                IsFeatured = d.Type != HeadlineType.Standard,
                IsPublished = true,
                PublishedDate = published,
                ArticleDate = published.AddHours(-6),
                IsArchived = d.Archived,
                ArchivedDate = d.Archived ? published.AddDays(7) : null,
                SubmittedBy = d.SubmittedBy,
                ShowContributorName = d.SubmittedBy != null,
                IsDemo = true,
                CreatedBy = "demo-seed",
                ModifiedBy = "demo-seed",
                CreatedDate = published,
            };
            db.NewsStories.Add(story);
            map[d.Key] = story;
        }
        await db.SaveChangesAsync();

        foreach (var s in map.Values)
            db.PublishedUrlHistory.Add(new PublishedUrlHistory
            {
                NormalizedUrl = s.NormalizedUrl, OriginalUrl = s.OriginalArticleUrl, StoryId = s.StoryId, Headline = s.Headline,
                FirstPublishedDate = s.PublishedDate!.Value
            });

        // Two sample pending submissions so the review queue can be demonstrated.
        db.StorySubmissions.AddRange(
            new StorySubmission
            {
                OriginalUrl = "https://example.com/demo/submission-chino-garden-club-donates-vegetables",
                NormalizedUrl = "example.com/demo/submission-chino-garden-club-donates-vegetables",
                SuggestedHeadline = "Chino Garden Club Donates 2,000 Pounds of Vegetables", ContributorName = "Linda K.", AllowNameDisplay = true,
                Comments = "(Demonstration submission.) My neighbor is in this club — they work so hard!", Status = SubmissionStatus.Pending
            },
            new StorySubmission
            {
                OriginalUrl = "https://example.com/demo/submission-perris-dad-coaches-every-kid",
                NormalizedUrl = "example.com/demo/submission-perris-dad-coaches-every-kid",
                SuggestedHeadline = "Perris Dad Coaches Every Kid Who Wants to Play", Comments = "(Demonstration submission.)",
                Status = SubmissionStatus.Pending
            });
        await db.SaveChangesAsync();

        var ads = await db.Advertisements.ToDictionaryAsync(a => a.AdvertisementName);
        LayoutService.ItemModel S(string key, HeadlineSize? size = null) => new() { Type = LayoutItemType.Story, StoryId = map[key].StoryId, FontSize = size };
        LayoutService.ItemModel A(string name) => new() { Type = LayoutItemType.Advertisement, AdId = ads[name].AdvertisementId };
        LayoutService.SectionModel Sec(SectionType t, params List<LayoutService.ItemModel>[] slots) => new() { Type = t, Slots = slots.ToList() };

        var model = new List<LayoutService.SectionModel>
        {
            Sec(SectionType.Full, [S("lead")]),
            Sec(SectionType.WideLeft, [S("science"), S("bakery")], [A("KMEN 129 — Remember When"), S("teacher"), S("dog")]),
            Sec(SectionType.ThreeColumns,
                [S("shelter"), S("seniors"), S("friends")],
                [S("trails"), S("gift"), S("hats"), S("goat")],
                [A("RADS10 — Great Local Deals"), S("eagles"), S("trees")]),
            Sec(SectionType.Full, [A("Bypass and Save — Full-Width")]),
            Sec(SectionType.WideRight, [S("veterans"), S("anniversary"), S("ukulele")], [S("firefighter"), S("repairs"), A("RADS10 — Clip & Save Coupon")]),
            Sec(SectionType.ThreeColumns,
                [S("guard"), S("lemonade"), S("foodbank")],
                [A("House Ad — Submit a Story"), S("libraries"), S("orchestra")],
                [S("shoes"), S("tortoise"), A("Bypass and Save — Why Pay More?")]),
            Sec(SectionType.Full, [A("KMEN 129 — Full-Width Banner")]),
            Sec(SectionType.ThreeColumns, [S("mail")], [S("robotics")], [A("House Ad — Advertise With Us")]),
        };

        var existing = await db.HomepageLayouts.Include(l => l.Sections).ToListAsync();
        db.HomepageLayouts.RemoveRange(existing);
        await db.SaveChangesAsync();
        foreach (var status in new[] { LayoutStatus.Published, LayoutStatus.Draft })
        {
            db.HomepageLayouts.Add(new HomepageLayout
            {
                Status = status, ModifiedDate = now, ModifiedBy = "demo-seed", PublishedDate = status == LayoutStatus.Published ? now : null,
                Sections = model.Select((s, si) => new HomepageLayoutSection
                {
                    Position = si,
                    SectionType = s.Type,
                    Items = s.Slots.SelectMany((slot, slotIndex) => slot.Select((it, pos) => new HomepageLayoutItem
                    {
                        SlotIndex = slotIndex, Position = pos, ItemType = it.Type,
                        StoryId = it.StoryId, AdvertisementId = it.AdId, FontSize = it.FontSize
                    })).ToList()
                }).ToList()
            });
        }
        await db.SaveChangesAsync();
    }
}
