using IEHappyNews.Core;
using IEHappyNews.Infrastructure;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace IEHappyNews.Api.Infrastructure;

/// <summary>Resolves the website from the request hostname (approved SiteDomains only). Clients can never choose a SiteId.</summary>
public sealed class TenantResolutionMiddleware(RequestDelegate next)
{
    // /api/bid is BidAggregator and /api/takeoff is TakeoffXpress, separate products hosted in this API: they belong to no newspaper.
    private static bool NeedsTenant(PathString path) =>
        (path.StartsWithSegments("/api") && !path.StartsWithSegments("/api/bid") && !path.StartsWithSegments("/api/takeoff")) || path.StartsWithSegments("/media") ||
        path.Equals("/sitemap.xml", StringComparison.OrdinalIgnoreCase) || path.Equals("/robots.txt", StringComparison.OrdinalIgnoreCase);

    public async Task InvokeAsync(HttpContext ctx, SiteResolver resolver, ITenantContext tenant)
    {
        if (NeedsTenant(ctx.Request.Path) && !ctx.Request.Path.StartsWithSegments("/api/health"))
        {
            var host = ctx.Request.Host.Host;
            var siteId = await resolver.ResolveAsync(host);
            if (siteId is null)
            {
                ctx.Response.StatusCode = StatusCodes.Status404NotFound;
                await ctx.Response.WriteAsJsonAsync(new ProblemDetails { Status = 404, Title = "This website is not configured." });
                return;
            }
            tenant.SetSite(siteId.Value, host.ToLowerInvariant());
        }
        await next(ctx);
    }
}

public sealed class SecurityHeadersMiddleware(RequestDelegate next, IWebHostEnvironment env)
{
    public Task InvokeAsync(HttpContext ctx)
    {
        ctx.Response.OnStarting(() =>
        {
            var h = ctx.Response.Headers;
            h["X-Content-Type-Options"] = "nosniff";
            h["X-Frame-Options"] = "DENY";
            h["Referrer-Policy"] = "strict-origin-when-cross-origin";
            h["Permissions-Policy"] = "camera=(), microphone=(), geolocation=(), payment=()";
            h["Cross-Origin-Opener-Policy"] = "same-origin";
            if (!(env.IsDevelopment() && ctx.Request.Path.StartsWithSegments("/swagger")))
                h["Content-Security-Policy"] = ctx.Request.Path.StartsWithSegments("/media")
                    ? "default-src 'none'; img-src 'self'; style-src 'unsafe-inline'; sandbox"
                    : "default-src 'none'; frame-ancestors 'none'";
            h.Remove("Server");
            h.Remove("X-Powered-By");
            return Task.CompletedTask;
        });
        return next(ctx);
    }
}

/// <summary>Centralized exception handling: expected errors become ProblemDetails; unexpected errors are logged and hidden.</summary>
public sealed class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger, IProblemDetailsService problems) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext ctx, Exception exception, CancellationToken ct)
    {
        ProblemDetails pd;
        switch (exception)
        {
            case AppValidationException v:
                pd = new ValidationProblemDetails(v.Errors) { Status = 400, Title = v.Message };
                break;
            case ConflictException c:
                pd = new ProblemDetails { Status = 409, Title = c.Message };
                if (c.Payload != null) pd.Extensions["duplicate"] = c.Payload;
                break;
            case AppException a:
                pd = new ProblemDetails { Status = a.StatusCode, Title = a.Message };
                break;
            case BadHttpRequestException b:
                pd = new ProblemDetails { Status = b.StatusCode, Title = "The request could not be processed." };
                break;
            default:
                logger.LogError(exception, "Unhandled exception for {Method} {Path}", ctx.Request.Method, ctx.Request.Path);
                pd = new ProblemDetails { Status = 500, Title = "Something went wrong. Please try again." };
                break;
        }
        ctx.Response.StatusCode = pd.Status ?? 500;
        return await problems.TryWriteAsync(new ProblemDetailsContext { HttpContext = ctx, ProblemDetails = pd, Exception = exception });
    }
}
