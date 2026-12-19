using IEHappyNews.Api.Infrastructure;
using IEHappyNews.Core.Dtos;
using IEHappyNews.Core.Entities;
using IEHappyNews.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace IEHappyNews.Api.Controllers;

/// <summary>Base for every Wire Room endpoint: authenticated member of this website + CSRF protection.</summary>
[ApiController]
[Authorize(Policy = Policies.WireRoom)]
[ValidateCsrf]
public abstract class WireRoomController : ControllerBase;

[Route("api/admin")]
public class DashboardController(AnalyticsService analytics, AuditService audit) : WireRoomController
{
    [HttpGet("dashboard")]
    public Task<DashboardDto> Dashboard() => analytics.DashboardAsync();

    [HttpGet("audit")]
    public Task<IReadOnlyList<AuditLogDto>> Audit([FromQuery] int take = 30) => audit.RecentAsync(take);
}

[Route("api/admin/stories")]
public class StoriesController(StoryService stories) : WireRoomController
{
    [HttpGet]
    public Task<PagedResult<StoryListItemDto>> Query([FromQuery] StoryQuery query) => stories.QueryAsync(query);

    [HttpGet("{id:int}")]
    public Task<StoryDto> Get(int id) => stories.GetAsync(id);

    [HttpPost("check-url")]
    public Task<DuplicateCheckResult> CheckUrl([FromBody] UrlCheckRequest request) => stories.CheckDuplicateAsync(request.Url, request.ExcludeStoryId);

    [HttpPost]
    public async Task<ActionResult<StoryDto>> Create([FromBody] StoryUpsertRequest request)
    {
        var story = await stories.CreateAsync(request);
        return CreatedAtAction(nameof(Get), new { id = story.StoryId }, story);
    }

    [HttpPut("{id:int}")]
    public Task<StoryDto> Update(int id, [FromBody] StoryUpsertRequest request) => stories.UpdateAsync(id, request);

    [HttpPost("{id:int}/publish")]
    public Task<StoryDto> Publish(int id) => stories.PublishAsync(id);

    [HttpPost("{id:int}/unpublish")]
    public Task<StoryDto> Unpublish(int id) => stories.UnpublishAsync(id);

    [HttpPost("{id:int}/archive")]
    public Task<StoryDto> Archive(int id) => stories.ArchiveAsync(id);

    [HttpPost("{id:int}/restore")]
    public Task<StoryDto> Restore(int id) => stories.RestoreAsync(id);

    [HttpPost("{id:int}/feature")]
    public Task<StoryDto> Feature(int id, [FromQuery] bool featured = true) => stories.SetFeaturedAsync(id, featured);

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        await stories.DeleteAsync(id);
        return NoContent();
    }
}

[Route("api/admin/advertisements")]
public class AdvertisementsController(AdvertisementService ads) : WireRoomController
{
    [HttpGet]
    public Task<IReadOnlyList<AdvertisementDto>> List() => ads.ListAsync();

    [HttpGet("{id:int}")]
    public Task<AdvertisementDto> Get(int id) => ads.GetAsync(id);

    [HttpGet("{id:int}/preview")]
    public Task<PublicAdDto> Preview(int id) => ads.PreviewAsync(id);

    [HttpPost]
    public async Task<ActionResult<AdvertisementDto>> Create([FromBody] AdvertisementUpsertRequest request)
    {
        var ad = await ads.CreateAsync(request);
        return CreatedAtAction(nameof(Get), new { id = ad.AdvertisementId }, ad);
    }

    [HttpPut("{id:int}")]
    public Task<AdvertisementDto> Update(int id, [FromBody] AdvertisementUpsertRequest request) => ads.UpdateAsync(id, request);

    [HttpPost("{id:int}/activate")]
    public Task<AdvertisementDto> Activate(int id) => ads.SetActiveAsync(id, true);

    [HttpPost("{id:int}/deactivate")]
    public Task<AdvertisementDto> Deactivate(int id) => ads.SetActiveAsync(id, false);

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        await ads.DeleteAsync(id);
        return NoContent();
    }
}

[Route("api/admin/media")]
public class MediaAdminController(MediaService media) : WireRoomController
{
    [HttpGet]
    public Task<IReadOnlyList<MediaFileDto>> List() => media.ListAsync();

    [HttpPost]
    [RequestSizeLimit(4 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = 4 * 1024 * 1024)]
    public async Task<MediaFileDto> Upload(IFormFile file, [FromForm] string? purpose, CancellationToken ct)
    {
        await using var stream = file.OpenReadStream();
        return await media.UploadAsync(stream, file.Length, file.FileName, purpose, ct);
    }
}

[Route("api/admin/submissions")]
public class SubmissionsController(SubmissionService submissions) : WireRoomController
{
    [HttpGet]
    public Task<PagedResult<SubmissionDto>> List([FromQuery] SubmissionStatus? status, [FromQuery] int page = 1, [FromQuery] int pageSize = 20) =>
        submissions.ListAsync(status, page, pageSize);

    [HttpGet("counts")]
    public Task<SubmissionCountsDto> Counts() => submissions.CountsAsync();

    [HttpGet("{id:int}")]
    public Task<SubmissionDto> Get(int id) => submissions.GetAsync(id);

    [HttpPut("{id:int}")]
    public Task<SubmissionDto> Update(int id, [FromBody] SubmissionUpdateRequest request) => submissions.UpdateAsync(id, request);

    [HttpPost("{id:int}/status")]
    public Task<SubmissionDto> SetStatus(int id, [FromBody] SubmissionStatusRequest request) => submissions.SetStatusAsync(id, request);

    [HttpPost("{id:int}/publish")]
    public Task<StoryDto> Publish(int id, [FromBody] StoryUpsertRequest request) => submissions.PublishAsync(id, request);

    /// <summary>Photos are shown in the page; manuscripts are always downloaded, never opened on this site.</summary>
    [HttpGet("{id:int}/attachments/{fileId:int}")]
    public async Task<IActionResult> Attachment(int id, int fileId)
    {
        var f = await submissions.OpenAttachmentAsync(id, fileId);
        Response.Headers.CacheControl = "private, no-store";
        return f.IsImage ? File(f.Stream, f.ContentType) : File(f.Stream, f.ContentType, f.FileName);
    }

    [HttpPost("{id:int}/attachments/{fileId:int}/use-as-photo")]
    public Task<MediaFileDto> UseAsPhoto(int id, int fileId, CancellationToken ct) => submissions.CopyPhotoAsync(id, fileId, ct);

    [HttpDelete("{id:int}/attachments/{fileId:int}")]
    public async Task<IActionResult> DeleteAttachment(int id, int fileId)
    {
        await submissions.DeleteAttachmentAsync(id, fileId);
        return NoContent();
    }
}

[Route("api/admin/layout")]
public class LayoutController(LayoutService layout) : WireRoomController
{
    [HttpGet]
    public Task<LayoutEditorDto> Get() => layout.GetEditorAsync();

    [HttpPut]
    public Task<LayoutEditorDto> SaveDraft([FromBody] LayoutSaveRequest request) => layout.SaveDraftAsync(request);

    [HttpPost("publish")]
    public Task<LayoutEditorDto> Publish() => layout.PublishAsync();

    [HttpPost("discard")]
    public Task<LayoutEditorDto> Discard() => layout.DiscardDraftAsync();

    [HttpPost("lead")]
    public Task<LayoutEditorDto> SetLead([FromBody] SetLeadRequest request) => layout.SetLeadInDraftAsync(request.StoryId);
}

[Route("api/admin/analytics")]
public class AnalyticsController(AnalyticsService analytics) : WireRoomController
{
    [HttpGet("summary")]
    public Task<AnalyticsSummaryDto> Summary([FromQuery] string? range, [FromQuery] DateOnly? from, [FromQuery] DateOnly? to) =>
        analytics.SummaryAsync(range, from, to);

    [HttpGet("export")]
    public async Task<IActionResult> Export([FromQuery] string type = "daily", [FromQuery] string? range = null, [FromQuery] DateOnly? from = null, [FromQuery] DateOnly? to = null)
    {
        var (fileName, content) = await analytics.ExportCsvAsync(type, range, from, to);
        return File(System.Text.Encoding.UTF8.GetPreamble().Concat(System.Text.Encoding.UTF8.GetBytes(content)).ToArray(), "text/csv; charset=utf-8", fileName);
    }
}

[Route("api/admin/settings")]
public class SettingsController(SettingsService settings, StoryService stories) : WireRoomController
{
    [HttpGet]
    public Task<SiteSettingsDto> Get() => settings.GetAsync();

    [HttpPut]
    [Authorize(Policy = Policies.SiteAdmin)]
    public Task<SiteSettingsDto> Update([FromBody] SiteSettingsDto request) => settings.UpdateAsync(request);

    [HttpGet("options")]
    public object Options() => new
    {
        mastheadFonts = SettingsService.MastheadFonts,
        bodyFonts = SettingsService.BodyFonts,
        timeZones = new[] { "America/Los_Angeles", "America/Denver", "America/Phoenix", "America/Chicago", "America/New_York", "America/Anchorage", "Pacific/Honolulu" }
    };

    [HttpGet("categories")]
    public Task<IReadOnlyList<CategoryDto>> Categories() => settings.CategoriesAsync();

    [HttpPost("categories")]
    [Authorize(Policy = Policies.SiteAdmin)]
    public Task<CategoryDto> CreateCategory([FromBody] CategoryUpsertRequest r) => settings.SaveCategoryAsync(null, r);

    [HttpPut("categories/{id:int}")]
    [Authorize(Policy = Policies.SiteAdmin)]
    public Task<CategoryDto> UpdateCategory(int id, [FromBody] CategoryUpsertRequest r) => settings.SaveCategoryAsync(id, r);

    [HttpDelete("categories/{id:int}")]
    [Authorize(Policy = Policies.SiteAdmin)]
    public async Task<IActionResult> DeleteCategory(int id)
    {
        await settings.DeleteCategoryAsync(id);
        return NoContent();
    }

    [HttpGet("counties")]
    public Task<IReadOnlyList<CountyDto>> Counties() => settings.CountiesAsync();

    [HttpPost("counties")]
    [Authorize(Policy = Policies.SiteAdmin)]
    public Task<IReadOnlyList<CountyDto>> CreateCounty([FromBody] CountyUpsertRequest r) => settings.SaveCountyAsync(null, r);

    [HttpPut("counties/{id:int}")]
    [Authorize(Policy = Policies.SiteAdmin)]
    public Task<IReadOnlyList<CountyDto>> UpdateCounty(int id, [FromBody] CountyUpsertRequest r) => settings.SaveCountyAsync(id, r);

    [HttpPost("cities")]
    [Authorize(Policy = Policies.SiteAdmin)]
    public Task<IReadOnlyList<CountyDto>> CreateCity([FromBody] CityUpsertRequest r) => settings.SaveCityAsync(null, r);

    [HttpPut("cities/{id:int}")]
    [Authorize(Policy = Policies.SiteAdmin)]
    public Task<IReadOnlyList<CountyDto>> UpdateCity(int id, [FromBody] CityUpsertRequest r) => settings.SaveCityAsync(id, r);

    [HttpPost("remove-demo-content")]
    [Authorize(Policy = Policies.SiteAdmin)]
    public async Task<object> RemoveDemoContent() => new { removed = await stories.RemoveDemoContentAsync() };
}

[Route("api/admin/users")]
[Authorize(Policy = Policies.SiteAdmin)]
public class UsersController(UserAdminService users) : WireRoomController
{
    [HttpGet]
    public Task<IReadOnlyList<SiteUserDto>> List() => users.ListAsync();

    [HttpPost]
    public Task<SiteUserDto> Create([FromBody] CreateUserRequest request) => users.CreateAsync(request);

    [HttpPut("{userId}")]
    public Task<SiteUserDto> Update(string userId, [FromBody] UpdateUserRequest request) => users.UpdateAsync(userId, request);

    [HttpPost("{userId}/reset-password")]
    public async Task<IActionResult> ResetPassword(string userId, [FromBody] ChangePasswordRequest request)
    {
        await users.ResetPasswordAsync(userId, request.NewPassword);
        return NoContent();
    }

    [HttpDelete("{userId}")]
    public async Task<IActionResult> Remove(string userId)
    {
        await users.RemoveAsync(userId);
        return NoContent();
    }
}
