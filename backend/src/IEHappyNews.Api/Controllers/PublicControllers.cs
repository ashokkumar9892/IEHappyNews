using IEHappyNews.Api.Infrastructure;
using IEHappyNews.Core;
using IEHappyNews.Core.Dtos;
using IEHappyNews.Infrastructure.Data;
using IEHappyNews.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace IEHappyNews.Api.Controllers;

[ApiController]
[Route("api/public")]
[EnableRateLimiting("public")]
public class PublicController(PublicContentService content, LayoutService layout, SubmissionService submissions, IAuthorizationService authorization) : ControllerBase
{
    [HttpGet("site")]
    public Task<PublicSiteDto> Site() => content.GetSiteAsync();

    /// <summary>The homepage. Editors may pass preview=draft to see the unpublished draft layout.</summary>
    [HttpGet("homepage")]
    public async Task<HomepageDto> Homepage([FromQuery] string? preview)
    {
        var draft = false;
        if (string.Equals(preview, "draft", StringComparison.OrdinalIgnoreCase))
        {
            draft = (await authorization.AuthorizeAsync(User, Policies.WireRoom)).Succeeded;
            Response.Headers.CacheControl = "no-store";
        }
        return await layout.GetHomepageAsync(draft);
    }

    [HttpGet("feed")]
    public Task<StoryFeedDto> Latest([FromQuery] int page = 1) => content.GetFeedAsync("latest", null, page);

    [HttpGet("feed/category/{slug}")]
    public Task<StoryFeedDto> Category(string slug, [FromQuery] int page = 1) => content.GetFeedAsync("category", slug, page);

    [HttpGet("feed/county/{slug}")]
    public Task<StoryFeedDto> County(string slug, [FromQuery] int page = 1) => content.GetFeedAsync("county", slug, page);

    [HttpGet("back-issues")]
    public Task<BackIssuesDto> BackIssues([FromQuery] int? year, [FromQuery] int? month, [FromQuery] string? county,
        [FromQuery] string? category, [FromQuery] string? q, [FromQuery] int page = 1) =>
        content.GetBackIssuesAsync(year, month, county, category, q, page);

    [HttpGet("pages/{slug}")]
    public Task<PublicPageDto> Page(string slug) => content.GetPageAsync(slug.ToLowerInvariant());

    [HttpGet("submissions/token")]
    public SubmissionTokenDto SubmissionToken()
    {
        Response.Headers.CacheControl = "no-store";
        return submissions.IssueToken();
    }

    [HttpPost("submissions")]
    [EnableRateLimiting("submission")]
    public Task<PublicSubmissionResult> Submit([FromBody] PublicSubmissionRequest request) =>
        submissions.SubmitAsync(request, HttpContext.Traffic());

    /// <summary>The same form with a photograph or manuscript attached.</summary>
    [HttpPost("submissions/with-files")]
    [EnableRateLimiting("submission")]
    [RequestSizeLimit(MaxUploadBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxUploadBytes)]
    public Task<PublicSubmissionResult> SubmitWithFiles([FromForm] PublicSubmissionRequest request, List<IFormFile>? files) =>
        submissions.SubmitAsync(request, HttpContext.Traffic(),
            files?.Select(f => new SubmittedFile(f.FileName, f.Length, f.OpenReadStream)).ToList());

    private const long MaxUploadBytes = SubmissionService.MaxFiles * (long)SubmissionService.MaxFileBytes + 1024 * 1024;
}

[ApiController]
public class TrackingController(AnalyticsService analytics, AppDbContext db, ITenantContext tenant) : ControllerBase
{
    [HttpPost("api/track/pageview")]
    [EnableRateLimiting("tracking")]
    public async Task<IActionResult> PageView([FromBody] PageViewRequest request)
    {
        await analytics.RecordPageViewAsync(request, HttpContext.Traffic());
        return NoContent();
    }

    [HttpPost("api/track/impressions")]
    [EnableRateLimiting("tracking")]
    public async Task<IActionResult> Impressions([FromBody] ImpressionRequest request)
    {
        await analytics.RecordImpressionsAsync(request, HttpContext.Traffic());
        return NoContent();
    }

    /// <summary>Tracked redirect. The destination always comes from the approved story record — never from the request.</summary>
    [HttpGet("api/redirect/story/{id:int}")]
    public async Task<IActionResult> Story(int id)
    {
        var url = await analytics.StoryRedirectAsync(id, HttpContext.Traffic());
        return await RedirectOutAsync(url);
    }

    [HttpGet("api/redirect/advertisement/{id:int}")]
    public async Task<IActionResult> Advertisement(int id)
    {
        var url = await analytics.AdRedirectAsync(id, HttpContext.Traffic());
        return await RedirectOutAsync(url);
    }

    private async Task<IActionResult> RedirectOutAsync(string? url)
    {
        Response.Headers.CacheControl = "no-store";
        Response.Headers["X-Robots-Tag"] = "noindex";
        if (url is null || !Uri.TryCreate(url, UriKind.Absolute, out var u) || (u.Scheme != Uri.UriSchemeHttps && u.Scheme != Uri.UriSchemeHttp))
            return Redirect("/");

        // A destination on one of this site's own domains (house ads such as
        // "Submit a Happy News Story") is sent to the same page on whatever host the
        // visitor is using, so it keeps working before the primary domain is live and
        // on staging or preview hosts. Only the stored record's path is used.
        if (tenant.SiteId is int siteId)
        {
            var host = u.IdnHost.ToLowerInvariant();
            var ownDomain = await db.SiteDomains.AsNoTracking().AnyAsync(d => d.SiteId == siteId && d.Hostname == host);
            var local = u.PathAndQuery + u.Fragment;
            if (ownDomain && Url.IsLocalUrl(local)) return LocalRedirect(local);
        }
        return Redirect(u.AbsoluteUri);
    }
}

[ApiController]
public class SeoController(PublicContentService content, MediaService media) : ControllerBase
{
    [HttpGet("/sitemap.xml")]
    public async Task<IActionResult> Sitemap() => Content(await content.GetSitemapXmlAsync(), "application/xml; charset=utf-8");

    [HttpGet("/robots.txt")]
    public async Task<IActionResult> Robots() => Content(await content.GetRobotsTxtAsync(), "text/plain; charset=utf-8");

    /// <summary>Serves uploaded images for the current site only, with a strict content type.</summary>
    [HttpGet("/media/{fileName}")]
    public async Task<IActionResult> Media(string fileName)
    {
        var file = await media.OpenAsync(fileName);
        if (file is null) return NotFound();
        Response.Headers.CacheControl = "public, max-age=31536000, immutable";
        return File(file.Value.Stream, file.Value.ContentType, enableRangeProcessing: false);
    }

    [HttpGet("/api/health")]
    public IActionResult Health() => Ok(new { status = "ok", time = DateTime.UtcNow });
}
