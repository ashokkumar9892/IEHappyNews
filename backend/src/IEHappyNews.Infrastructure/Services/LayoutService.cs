using IEHappyNews.Core;
using IEHappyNews.Core.Dtos;
using IEHappyNews.Core.Entities;
using IEHappyNews.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace IEHappyNews.Infrastructure.Services;

/// <summary>
/// The homepage is a vertical list of sections (bands). Each section has fixed slots (column stacks)
/// determined by its type, and each slot holds an ordered list of stories and advertisements.
/// This model guarantees no overlap and no gaps, gives a natural reading order on every device,
/// and is easy to edit with drag and drop.
///
/// Each site has one Published layout (what visitors see) and one Draft layout (what editors change).
/// </summary>
public class LayoutService(AppDbContext db, ICurrentUser user, AuditService audit, SiteTimeService time)
{
    public const int MaxSections = 60;
    public const int MaxItemsPerSlot = 40;

    // ---------------- In-memory model ----------------
    public sealed class ItemModel
    {
        public LayoutItemType Type { get; init; }
        public int? StoryId { get; init; }
        public int? AdId { get; init; }
        public HeadlineSize? FontSize { get; set; }
        public bool Matches(LayoutItemType t, int id) => Type == t && (t == LayoutItemType.Story ? StoryId == id : AdId == id);
    }

    public sealed class SectionModel
    {
        public SectionType Type { get; set; }
        public List<List<ItemModel>> Slots { get; set; } = [];
        public static SectionModel Create(SectionType type) =>
            new() { Type = type, Slots = SectionSlots.SpansFor(type).Select(_ => new List<ItemModel>()).ToList() };
    }

    public static List<SectionModel> DefaultSkeleton() =>
    [
        SectionModel.Create(SectionType.Full),
        SectionModel.Create(SectionType.WideLeft),
        SectionModel.Create(SectionType.ThreeColumns),
        SectionModel.Create(SectionType.Full),
        SectionModel.Create(SectionType.ThreeColumns)
    ];

    private static List<SectionModel> ToModel(HomepageLayout layout) =>
        layout.Sections.OrderBy(s => s.Position).Select(s =>
        {
            var m = SectionModel.Create(s.SectionType);
            foreach (var item in s.Items.OrderBy(i => i.SlotIndex).ThenBy(i => i.Position))
            {
                var slot = Math.Clamp(item.SlotIndex, 0, m.Slots.Count - 1);
                m.Slots[slot].Add(new ItemModel { Type = item.ItemType, StoryId = item.StoryId, AdId = item.AdvertisementId, FontSize = item.FontSize });
            }
            return m;
        }).ToList();

    private static List<HomepageLayoutSection> ToEntities(IEnumerable<SectionModel> model) =>
        model.Select((s, si) => new HomepageLayoutSection
        {
            Position = si,
            SectionType = s.Type,
            Items = s.Slots.SelectMany((slot, slotIndex) => slot.Select((it, pos) => new HomepageLayoutItem
            {
                SlotIndex = slotIndex,
                Position = pos,
                ItemType = it.Type,
                StoryId = it.Type == LayoutItemType.Story ? it.StoryId : null,
                AdvertisementId = it.Type == LayoutItemType.Advertisement ? it.AdId : null,
                FontSize = it.FontSize
            })).ToList()
        }).ToList();

    private static string Signature(IEnumerable<SectionModel> model) =>
        string.Join("|", model.Select(s => $"{(int)s.Type}:" + string.Join("/", s.Slots.Select(slot =>
            string.Join(",", slot.Select(i => $"{(int)i.Type}-{i.StoryId ?? i.AdId}-{(int?)i.FontSize}"))))));

    // ---------------- Persistence ----------------
    private Task<HomepageLayout?> LoadAsync(LayoutStatus status, bool tracking = true)
    {
        IQueryable<HomepageLayout> q = db.HomepageLayouts.Include(l => l.Sections).ThenInclude(s => s.Items);
        if (!tracking) q = q.AsNoTracking();
        return q.AsSplitQuery().SingleOrDefaultAsync(l => l.Status == status);
    }

    /// <summary>Returns the layout, creating the published skeleton and/or a draft copy when missing.</summary>
    public async Task<HomepageLayout> GetOrCreateAsync(LayoutStatus status)
    {
        var layout = await LoadAsync(status);
        if (layout != null) return layout;

        List<SectionModel> model;
        if (status == LayoutStatus.Draft)
        {
            var published = await GetOrCreateAsync(LayoutStatus.Published);
            model = ToModel(published);
        }
        else model = DefaultSkeleton();

        layout = new HomepageLayout
        {
            Status = status,
            ModifiedDate = DateTime.UtcNow,
            ModifiedBy = user.UserName,
            PublishedDate = status == LayoutStatus.Published ? DateTime.UtcNow : null,
            Sections = ToEntities(model)
        };
        db.HomepageLayouts.Add(layout);
        await db.SaveChangesAsync();
        return layout;
    }

    private async Task ReplaceAsync(HomepageLayout layout, List<SectionModel> model)
    {
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var tx = db.Database.CurrentTransaction == null ? await db.Database.BeginTransactionAsync() : null;
            db.HomepageLayoutSections.RemoveRange(layout.Sections);
            await db.SaveChangesAsync();
            layout.Sections = ToEntities(model);
            layout.ModifiedDate = DateTime.UtcNow;
            layout.ModifiedBy = user.UserName;
            await db.SaveChangesAsync();
            if (tx != null) await tx.CommitAsync();
        });
    }

    /// <summary>Applies a change to both the published and the draft layouts (used for automatic placement and removal).</summary>
    private async Task MutateAllAsync(Func<List<SectionModel>, bool> mutate)
    {
        foreach (var status in new[] { LayoutStatus.Published, LayoutStatus.Draft })
        {
            var layout = status == LayoutStatus.Published ? await GetOrCreateAsync(status) : await LoadAsync(status);
            if (layout == null) continue;
            var model = ToModel(layout);
            if (mutate(model)) await ReplaceAsync(layout, model);
        }
    }

    // ---------------- Automatic placement ----------------
    public static bool Contains(List<SectionModel> model, LayoutItemType type, int id) =>
        model.Any(s => s.Slots.Any(slot => slot.Any(i => i.Matches(type, id))));

    public static bool Remove(List<SectionModel> model, LayoutItemType type, int id)
    {
        var removed = false;
        foreach (var slot in model.SelectMany(s => s.Slots))
            removed |= slot.RemoveAll(i => i.Matches(type, id)) > 0;
        return removed;
    }

    private static int FirstIndex(List<SectionModel> model, params SectionType[] types) =>
        model.FindIndex(s => types.Contains(s.Type));

    private static int WideSlot(SectionModel s) => s.Type == SectionType.WideRight ? 1 : 0;
    private static int NarrowSlot(SectionModel s) => s.Type == SectionType.WideRight ? 0 : 1;

    private static void InsertFeatured(List<SectionModel> model, ItemModel item)
    {
        var idx = FirstIndex(model, SectionType.WideLeft, SectionType.WideRight);
        if (idx < 0)
        {
            idx = model.Count > 0 && model[0].Type == SectionType.Full ? 1 : 0;
            model.Insert(idx, SectionModel.Create(SectionType.WideLeft));
        }
        model[idx].Slots[WideSlot(model[idx])].Insert(0, item);
    }

    private static void InsertStandard(List<SectionModel> model, ItemModel item)
    {
        var idx = FirstIndex(model, SectionType.ThreeColumns);
        if (idx < 0)
        {
            var wide = FirstIndex(model, SectionType.WideLeft, SectionType.WideRight);
            idx = wide >= 0 ? wide + 1 : model.Count;
            model.Insert(idx, SectionModel.Create(SectionType.ThreeColumns));
        }
        var sec = model[idx];
        // Put the story at the top of the column holding the fewest stories (columns stay balanced).
        var slot = Enumerable.Range(0, sec.Slots.Count)
            .OrderBy(i => sec.Slots[i].Count(x => x.Type == LayoutItemType.Story)).ThenBy(i => i).First();
        sec.Slots[slot].Insert(0, item);
    }

    public static void PlaceStory(List<SectionModel> model, int storyId, HeadlineType type)
    {
        if (Contains(model, LayoutItemType.Story, storyId)) return;
        var item = new ItemModel { Type = LayoutItemType.Story, StoryId = storyId };
        switch (type)
        {
            case HeadlineType.Lead:
                SetLead(model, storyId);
                break;
            case HeadlineType.Featured:
                InsertFeatured(model, item);
                break;
            default:
                InsertStandard(model, item);
                break;
        }
    }

    /// <summary>Makes the story the lead: it moves into the top full-width section; any previous lead stories are demoted to featured.</summary>
    public static void SetLead(List<SectionModel> model, int storyId)
    {
        Remove(model, LayoutItemType.Story, storyId);
        if (model.Count == 0 || model[0].Type != SectionType.Full)
            model.Insert(0, SectionModel.Create(SectionType.Full));
        var leadSlot = model[0].Slots[0];
        var demoted = leadSlot.Where(i => i.Type == LayoutItemType.Story).ToList();
        leadSlot.RemoveAll(i => i.Type == LayoutItemType.Story);
        leadSlot.Insert(0, new ItemModel { Type = LayoutItemType.Story, StoryId = storyId, FontSize = HeadlineSize.ExtraLarge });
        foreach (var d in Enumerable.Reverse(demoted))
            InsertFeatured(model, new ItemModel { Type = LayoutItemType.Story, StoryId = d.StoryId, FontSize = HeadlineSize.Large });
    }

    public static void PlaceAd(List<SectionModel> model, int adId, int span)
    {
        if (Contains(model, LayoutItemType.Advertisement, adId)) return;
        var item = new ItemModel { Type = LayoutItemType.Advertisement, AdId = adId };
        if (span >= 3)
        {
            var sec = SectionModel.Create(SectionType.Full);
            sec.Slots[0].Add(item);
            model.Insert(Math.Min(3, model.Count), sec);
        }
        else if (span == 2)
        {
            var idx = FirstIndex(model, SectionType.WideLeft, SectionType.WideRight);
            if (idx < 0) { model.Add(SectionModel.Create(SectionType.WideLeft)); idx = model.Count - 1; }
            model[idx].Slots[WideSlot(model[idx])].Add(item);
        }
        else
        {
            var idx = FirstIndex(model, SectionType.ThreeColumns);
            if (idx < 0) { model.Add(SectionModel.Create(SectionType.ThreeColumns)); idx = model.Count - 1; }
            model[idx].Slots[^1].Add(item);
        }
    }

    public Task PlaceStoryEverywhereAsync(NewsStory story) =>
        MutateAllAsync(m =>
        {
            if (Contains(m, LayoutItemType.Story, story.StoryId)) return false;
            PlaceStory(m, story.StoryId, story.HeadlineType);
            return true;
        });

    public Task RemoveStoryEverywhereAsync(int storyId) => MutateAllAsync(m => Remove(m, LayoutItemType.Story, storyId));

    public Task PlaceAdEverywhereAsync(Advertisement ad) =>
        MutateAllAsync(m =>
        {
            if (Contains(m, LayoutItemType.Advertisement, ad.AdvertisementId)) return false;
            PlaceAd(m, ad.AdvertisementId, ad.ColumnSpan);
            return true;
        });

    public Task RemoveAdEverywhereAsync(int adId) => MutateAllAsync(m => Remove(m, LayoutItemType.Advertisement, adId));

    /// <summary>When a story's size changes in the story editor, layout items follow the story default again.</summary>
    public Task ResetStorySizeAsync(int storyId) =>
        MutateAllAsync(m =>
        {
            var changed = false;
            foreach (var i in m.SelectMany(s => s.Slots).SelectMany(x => x).Where(i => i.Matches(LayoutItemType.Story, storyId) && i.FontSize != null))
            { i.FontSize = null; changed = true; }
            return changed;
        });

    public async Task<HashSet<int>> StoryIdsOnHomepageAsync() =>
        (await db.HomepageLayoutItems.AsNoTracking()
            .Where(i => i.StoryId != null && db.HomepageLayoutSections.Any(s => s.HomepageLayoutSectionId == i.HomepageLayoutSectionId
                && db.HomepageLayouts.Any(l => l.HomepageLayoutId == s.HomepageLayoutId && l.Status == LayoutStatus.Published)))
            .Select(i => i.StoryId!.Value).ToListAsync()).ToHashSet();

    public async Task<HashSet<int>> AdIdsOnHomepageAsync() =>
        (await db.HomepageLayoutItems.AsNoTracking()
            .Where(i => i.AdvertisementId != null && db.HomepageLayoutSections.Any(s => s.HomepageLayoutSectionId == i.HomepageLayoutSectionId
                && db.HomepageLayouts.Any(l => l.HomepageLayoutId == s.HomepageLayoutId && l.Status == LayoutStatus.Published)))
            .Select(i => i.AdvertisementId!.Value).ToListAsync()).ToHashSet();

    // ---------------- Editor ----------------
    public async Task<LayoutEditorDto> GetEditorAsync()
    {
        var draft = await GetOrCreateAsync(LayoutStatus.Draft);
        var published = await GetOrCreateAsync(LayoutStatus.Published);
        var model = ToModel(draft);
        var now = DateTime.UtcNow;
        var tz = await time.GetTimeZoneAsync();

        var storyIds = model.SelectMany(s => s.Slots).SelectMany(x => x).Where(i => i.StoryId != null).Select(i => i.StoryId!.Value).ToList();
        var adIds = model.SelectMany(s => s.Slots).SelectMany(x => x).Where(i => i.AdId != null).Select(i => i.AdId!.Value).ToList();
        var stories = await db.NewsStories.AsNoTracking().Include(s => s.City).Where(s => storyIds.Contains(s.StoryId)).ToDictionaryAsync(s => s.StoryId);
        var ads = await db.Advertisements.AsNoTracking().Where(a => adIds.Contains(a.AdvertisementId)).ToDictionaryAsync(a => a.AdvertisementId);

        string Local(DateTime? d) => d is null ? "" : TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(d.Value, DateTimeKind.Utc), tz).ToString("MMM d, h:mm tt", SiteTimeService.Culture);

        LayoutItemEditorDto Describe(ItemModel i)
        {
            if (i.Type == LayoutItemType.Story)
            {
                if (!stories.TryGetValue(i.StoryId!.Value, out var s))
                    return new(i.Type, i.StoryId, null, i.FontSize, "(missing story)", null, false, "This story no longer exists.", HeadlineSize.Medium);
                var status = Visibility.StoryStatus(s, now);
                string? warning = status switch
                {
                    "Draft" => "Draft — not visible until published.",
                    "Scheduled" => $"Scheduled — appears {Local(s.PublishedDate)}.",
                    "Archived" => "Archived — not visible.",
                    "Deleted" => "Deleted — not visible.",
                    _ => null
                };
                return new(i.Type, i.StoryId, null, i.FontSize, s.Headline, $"{s.NewsSource}{(s.City != null ? " · " + s.City.Name : "")}", status == "Published", warning, s.FontSize);
            }
            if (!ads.TryGetValue(i.AdId!.Value, out var a))
                return new(i.Type, null, i.AdId, i.FontSize, "(missing advertisement)", null, false, "This advertisement no longer exists.", HeadlineSize.Medium);
            var adStatus = Visibility.AdStatus(a, now);
            return new(i.Type, null, i.AdId, i.FontSize, a.AdvertisementName, $"Advertisement · {a.AdvertiserName}", adStatus == "Running",
                adStatus == "Running" ? null : $"{adStatus} — not visible.", HeadlineSize.Medium);
        }

        var sections = model.Select(s => new LayoutSectionEditorDto(s.Type,
            s.Slots.Select(slot => (IReadOnlyList<LayoutItemEditorDto>)slot.Select(Describe).ToList()).ToList())).ToList();

        var storySet = storyIds.ToHashSet();
        var availableStories = await db.NewsStories.AsNoTracking().Include(s => s.City)
            .Where(s => !s.IsDeleted && !s.IsArchived && s.IsPublished && !storySet.Contains(s.StoryId))
            .OrderByDescending(s => s.PublishedDate).Take(150).ToListAsync();
        var adSet = adIds.ToHashSet();
        var availableAds = await db.Advertisements.AsNoTracking()
            .Where(a => !a.IsDeleted && !adSet.Contains(a.AdvertisementId))
            .OrderBy(a => a.DisplayOrder).ThenBy(a => a.AdvertisementName).ToListAsync();

        return new LayoutEditorDto(
            sections,
            availableStories.Select(s => new AvailableItemDto(LayoutItemType.Story, s.StoryId, s.Headline,
                $"{s.NewsSource}{(s.City != null ? " · " + s.City.Name : "")}", s.HeadlineType, s.FontSize, s.ColumnSpan, Visibility.IsPublic(s, now))).ToList(),
            availableAds.Select(a => new AvailableItemDto(LayoutItemType.Advertisement, a.AdvertisementId, a.AdvertisementName,
                $"{a.AdvertiserName} · {Visibility.AdStatus(a, now)}", null, HeadlineSize.Medium, a.ColumnSpan, Visibility.IsRunning(a, now))).ToList(),
            Signature(model) != Signature(ToModel(published)),
            draft.ModifiedDate, draft.ModifiedBy, published.PublishedDate, published.PublishedBy);
    }

    public async Task<LayoutEditorDto> SaveDraftAsync(LayoutSaveRequest request)
    {
        if (request.Sections is null) throw new AppValidationException("sections", "The layout is empty.");
        if (request.Sections.Count > MaxSections) throw new AppValidationException("sections", $"A homepage can have at most {MaxSections} sections.");

        var model = new List<SectionModel>();
        var seen = new HashSet<string>();
        var storyIds = new HashSet<int>();
        var adIds = new HashSet<int>();
        foreach (var s in request.Sections)
        {
            if (!Enum.IsDefined(s.Type)) throw new AppValidationException("sections", "Unknown section type.");
            var expected = SectionSlots.SpansFor(s.Type).Length;
            if (s.Slots is null || s.Slots.Count != expected)
                throw new AppValidationException("sections", $"A {s.Type} section must have {expected} column(s).");
            var section = SectionModel.Create(s.Type);
            for (var i = 0; i < expected; i++)
            {
                var slot = s.Slots[i] ?? [];
                if (slot.Count > MaxItemsPerSlot) throw new AppValidationException("sections", "Too many items in one column.");
                foreach (var it in slot)
                {
                    var key = it.ItemType == LayoutItemType.Story ? $"s{it.StoryId}" : $"a{it.AdvertisementId}";
                    if (it.ItemType == LayoutItemType.Story && it.StoryId is null || it.ItemType == LayoutItemType.Advertisement && it.AdvertisementId is null || !Enum.IsDefined(it.ItemType))
                        throw new AppValidationException("sections", "Invalid layout item.");
                    if (!seen.Add(key)) throw new AppValidationException("sections", "An item appears more than once on the page.");
                    if (it.FontSize is not null && !Enum.IsDefined(it.FontSize.Value)) throw new AppValidationException("sections", "Invalid headline size.");
                    if (it.ItemType == LayoutItemType.Story) storyIds.Add(it.StoryId!.Value); else adIds.Add(it.AdvertisementId!.Value);
                    section.Slots[i].Add(new ItemModel
                    {
                        Type = it.ItemType,
                        StoryId = it.ItemType == LayoutItemType.Story ? it.StoryId : null,
                        AdId = it.ItemType == LayoutItemType.Advertisement ? it.AdvertisementId : null,
                        FontSize = it.FontSize
                    });
                }
            }
            model.Add(section);
        }

        // Every referenced item must belong to this site (query filters enforce the tenant) and not be deleted.
        var validStories = await db.NewsStories.Where(x => storyIds.Contains(x.StoryId) && !x.IsDeleted).CountAsync();
        var validAds = await db.Advertisements.Where(x => adIds.Contains(x.AdvertisementId) && !x.IsDeleted).CountAsync();
        if (validStories != storyIds.Count || validAds != adIds.Count)
            throw new AppValidationException("sections", "The layout references stories or advertisements that are not available.");

        var draft = await GetOrCreateAsync(LayoutStatus.Draft);
        await ReplaceAsync(draft, model);
        return await GetEditorAsync();
    }

    public async Task<LayoutEditorDto> PublishAsync()
    {
        var draft = await GetOrCreateAsync(LayoutStatus.Draft);
        var published = await GetOrCreateAsync(LayoutStatus.Published);
        await ReplaceAsync(published, ToModel(draft));
        published.PublishedDate = DateTime.UtcNow;
        published.PublishedBy = user.UserName;
        audit.Log("PublishLayout", "HomepageLayout", published.HomepageLayoutId);
        await db.SaveChangesAsync();
        return await GetEditorAsync();
    }

    public async Task<LayoutEditorDto> DiscardDraftAsync()
    {
        var draft = await GetOrCreateAsync(LayoutStatus.Draft);
        var published = await GetOrCreateAsync(LayoutStatus.Published);
        await ReplaceAsync(draft, ToModel(published));
        audit.Log("DiscardLayoutDraft", "HomepageLayout", draft.HomepageLayoutId);
        await db.SaveChangesAsync();
        return await GetEditorAsync();
    }

    public async Task<LayoutEditorDto> SetLeadInDraftAsync(int storyId)
    {
        var story = await db.NewsStories.FirstOrDefaultAsync(s => s.StoryId == storyId && !s.IsDeleted) ?? throw new NotFoundException("Story not found.");
        var draft = await GetOrCreateAsync(LayoutStatus.Draft);
        var model = ToModel(draft);
        SetLead(model, story.StoryId);
        await ReplaceAsync(draft, model);
        return await GetEditorAsync();
    }

    // ---------------- Public rendering ----------------
    public async Task<HomepageDto> GetHomepageAsync(bool draft)
    {
        var layout = (draft ? await LoadAsync(LayoutStatus.Draft, false) : null) ?? await LoadAsync(LayoutStatus.Published, false);
        var model = layout is null ? [] : ToModel(layout);
        var now = DateTime.UtcNow;

        var storyIds = model.SelectMany(s => s.Slots).SelectMany(x => x).Where(i => i.StoryId != null).Select(i => i.StoryId!.Value).ToList();
        var adIds = model.SelectMany(s => s.Slots).SelectMany(x => x).Where(i => i.AdId != null).Select(i => i.AdId!.Value).ToList();

        var stories = await db.NewsStories.AsNoTracking().WithRefs().Where(Visibility.PublicStory(now))
            .Where(s => storyIds.Contains(s.StoryId)).ToDictionaryAsync(s => s.StoryId);
        var ads = await db.Advertisements.AsNoTracking().Where(Visibility.RunningAd(now))
            .Where(a => adIds.Contains(a.AdvertisementId)).ToDictionaryAsync(a => a.AdvertisementId);

        var sections = new List<HomepageSectionDto>();
        foreach (var s in model)
        {
            var spans = SectionSlots.SpansFor(s.Type);
            var slots = new List<HomepageSlotDto>();
            for (var i = 0; i < s.Slots.Count; i++)
            {
                var items = new List<HomepageItemDto>();
                foreach (var it in s.Slots[i])
                {
                    if (it.Type == LayoutItemType.Story && stories.TryGetValue(it.StoryId!.Value, out var st))
                        items.Add(new HomepageItemDto(it.Type, it.FontSize ?? st.FontSize, Mapping.ToPublic(st, it.FontSize), null));
                    else if (it.Type == LayoutItemType.Advertisement && ads.TryGetValue(it.AdId!.Value, out var ad))
                        items.Add(new HomepageItemDto(it.Type, HeadlineSize.Medium, null, Mapping.ToPublic(ad)));
                }
                // Empty slots are dropped so the remaining columns share the width — no gaps on the page.
                if (items.Count > 0) slots.Add(new HomepageSlotDto(spans[i], items));
            }
            if (slots.Count > 0) sections.Add(new HomepageSectionDto(s.Type, slots));
        }

        var placed = storyIds.ToHashSet();
        var briefs = await db.NewsStories.AsNoTracking().WithRefs().Where(Visibility.PublicStory(now))
            .Where(s => !placed.Contains(s.StoryId))
            .OrderByDescending(s => s.PublishedDate).Take(30).ToListAsync();

        return new HomepageDto(sections, briefs.Select(s => Mapping.ToPublic(s)).ToList(), draft);
    }
}
