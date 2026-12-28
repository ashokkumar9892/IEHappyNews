using System.Security.Claims;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using TakeoffXpress.Api.Data;
using TakeoffXpress.Api.Services;

namespace TakeoffXpress.Api;

public static class Policies
{
    public const string Staff = "TakeoffXpress.Staff", Admin = "TakeoffXpress.Admin", Checker = "TakeoffXpress.Checker";
}

/// <summary>The signed-in account, read from the database once per request, so switching an account off applies at once.</summary>
public class CurrentUser(TakeoffDbContext db, IHttpContextAccessor http)
{
    private TakeoffUser? user;
    private bool loaded;

    public async Task<TakeoffUser?> GetAsync()
    {
        if (loaded) return user;
        loaded = true;
        var principal = http.HttpContext?.User;
        if (principal?.FindFirstValue(ClaimTypes.NameIdentifier) is { } id)
        {
            user = await db.Users.FirstOrDefaultAsync(u => u.Id == id && u.IsActive);
            // A new password changes the security stamp, which ends the sign-ins made before it.
            if (user is not null && principal.FindFirstValue(new ClaimsIdentityOptions().SecurityStampClaimType) != user.SecurityStamp) user = null;
        }
        return user;
    }

    public async Task<TakeoffUser> RequireAsync() => await GetAsync() ?? throw new UnauthorizedAccessException();
}

public class StaffRequirement(UserRole? role) : IAuthorizationRequirement
{
    public UserRole? Role { get; } = role;
}

public class StaffHandler(CurrentUser current) : AuthorizationHandler<StaffRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, StaffRequirement requirement)
    {
        if (context.User.Identity?.IsAuthenticated == true && await current.GetAsync() is { } u && (requirement.Role is null || u.Role == requirement.Role)) context.Succeed(requirement);
    }
}

/// <summary>CSRF protection for cookie sign-ins: the website echoes the XSRF-TOKEN cookie in the X-XSRF-TOKEN header.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class ValidateCsrfAttribute : Attribute, IAsyncAuthorizationFilter
{
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var request = context.HttpContext.Request;
        if (HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method) || HttpMethods.IsOptions(request.Method)) return;
        try
        {
            await context.HttpContext.RequestServices.GetRequiredService<IAntiforgery>().ValidateRequestAsync(context.HttpContext);
        }
        catch (AntiforgeryValidationException)
        {
            context.Result = new ObjectResult(new ProblemDetails { Status = 400, Type = "csrf", Title = "Your session token has expired. Please try again." }) { StatusCode = 400 };
        }
    }
}

public sealed class TakeoffExceptionHandler(ILogger<TakeoffExceptionHandler> logger, IProblemDetailsService problems) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext ctx, Exception exception, CancellationToken ct)
    {
        // The host's other applications deal with their own.
        if (!ctx.Request.Path.StartsWithSegments(TakeoffXpressModule.BasePath)) return false;
        var (status, title) = exception switch
        {
            AppException a => (a.StatusCode, a.Message),
            DbUpdateConcurrencyException => (409, "Someone else just changed this job. Reload the page and try again."),
            BadHttpRequestException b => (b.StatusCode, b.StatusCode == 413 ? "The files are too big." : "The request could not be processed."),
            UnauthorizedAccessException => (401, "Please sign in."),
            _ => (500, "Something went wrong. Please try again.")
        };
        if (status == 500) logger.LogError(exception, "Unhandled exception for {Method} {Path}", ctx.Request.Method, ctx.Request.Path);
        ctx.Response.StatusCode = status;
        return await problems.TryWriteAsync(new ProblemDetailsContext { HttpContext = ctx, ProblemDetails = new ProblemDetails { Status = status, Title = title } });
    }
}
