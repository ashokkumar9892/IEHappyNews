using System.Security.Claims;
using IEHappyNews.Core;
using IEHappyNews.Core.Entities;
using IEHappyNews.Infrastructure.Data;
using IEHappyNews.Infrastructure.Services;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace IEHappyNews.Api.Infrastructure;

public static class Policies
{
    /// <summary>Any active Admin or Editor of the website resolved from the request hostname.</summary>
    public const string WireRoom = "WireRoom";
    /// <summary>Active Admin of the website resolved from the request hostname.</summary>
    public const string SiteAdmin = "SiteAdmin";
}

public sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private ClaimsPrincipal? Principal => accessor.HttpContext?.User;
    public string? UserId => Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
    public string? UserName => Principal?.Identity?.Name;
    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true;
}

public sealed class SiteMemberRequirement(string? role) : IAuthorizationRequirement
{
    public string? Role { get; } = role;
}

/// <summary>
/// Tenant isolation for administrators: a signed-in user is authorized only if they hold an active membership
/// for the website resolved from the request's approved hostname.
/// </summary>
public sealed class SiteMemberHandler(AppDbContext db, ITenantContext tenant) : AuthorizationHandler<SiteMemberRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, SiteMemberRequirement requirement)
    {
        if (!tenant.IsResolved) return;
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId is null) return;
        var membership = await db.UserSites.AsNoTracking()
            .Where(u => u.UserId == userId && u.User!.IsActive)
            .Select(u => u.Role).FirstOrDefaultAsync();
        if (membership is null) return;
        if (requirement.Role is null || membership == requirement.Role) context.Succeed(requirement);
    }
}

/// <summary>
/// CSRF protection for cookie-authenticated, state-changing requests. The SPA reads the XSRF-TOKEN cookie
/// and echoes it in the X-XSRF-TOKEN header (Angular does this automatically).
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class ValidateCsrfAttribute : Attribute, IAsyncAuthorizationFilter
{
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var method = context.HttpContext.Request.Method;
        if (HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method)) return;
        var antiforgery = context.HttpContext.RequestServices.GetRequiredService<IAntiforgery>();
        try
        {
            await antiforgery.ValidateRequestAsync(context.HttpContext);
        }
        catch (AntiforgeryValidationException)
        {
            context.Result = new ObjectResult(new ProblemDetails
            {
                Status = 400,
                Type = "csrf",
                Title = "Your security token has expired. Please try again."
            }) { StatusCode = 400 };
        }
    }
}

public static class HttpContextExtensions
{
    public const string XsrfCookieName = "XSRF-TOKEN";

    public static TrafficInfo Traffic(this HttpContext ctx) => new(
        ctx.Connection.RemoteIpAddress?.ToString(),
        ctx.Request.Headers.UserAgent.ToString() is { Length: > 0 } ua ? (ua.Length > 512 ? ua[..512] : ua) : null,
        ctx.Request.Headers.Referer.ToString() is { Length: > 0 } r ? r : null,
        ctx.User.Identity?.IsAuthenticated == true);

    /// <summary>Issues a fresh antiforgery token pair; the request token is readable by the SPA.</summary>
    public static void IssueXsrfCookie(this HttpContext ctx)
    {
        var antiforgery = ctx.RequestServices.GetRequiredService<IAntiforgery>();
        var tokens = antiforgery.GetAndStoreTokens(ctx);
        ctx.Response.Cookies.Append(XsrfCookieName, tokens.RequestToken!, new CookieOptions
        {
            HttpOnly = false,
            Secure = ctx.Request.IsHttps,
            SameSite = SameSiteMode.Strict,
            Path = "/"
        });
    }
}
