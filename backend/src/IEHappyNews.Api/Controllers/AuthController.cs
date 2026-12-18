using System.Security.Claims;
using IEHappyNews.Api.Infrastructure;
using IEHappyNews.Core.Dtos;
using IEHappyNews.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace IEHappyNews.Api.Controllers;

[ApiController]
[Route("api/auth")]
[ValidateCsrf]
public class AuthController(AuthService auth, PasswordResetService passwordReset) : ControllerBase
{
    /// <summary>Issues the XSRF-TOKEN cookie. Call before login and after any sign-in change.</summary>
    [HttpGet("csrf")]
    public IActionResult Csrf()
    {
        Response.Headers.CacheControl = "no-store";
        HttpContext.IssueXsrfCookie();
        return NoContent();
    }

    [HttpGet("setup-status")]
    public async Task<SetupStatusDto> SetupStatus() => new(await auth.SetupRequiredAsync(), passwordReset.IsAvailable);

    [HttpPost("setup")]
    [EnableRateLimiting("login")]
    public async Task<CurrentUserDto> Setup([FromBody] SetupRequest request)
    {
        var user = await auth.SetupAsync(request);
        return user;
    }

    [HttpPost("login")]
    [EnableRateLimiting("login")]
    public Task<CurrentUserDto> Login([FromBody] LoginRequest request) => auth.LoginAsync(request);

    /// <summary>Emails a one-time code. The answer is the same whether or not the account exists.</summary>
    [HttpPost("forgot-password")]
    [EnableRateLimiting("passwordReset")]
    public IActionResult ForgotPassword([FromBody] ForgotPasswordRequest request)
    {
        passwordReset.Request(request.Email);
        return Accepted();
    }

    [HttpPost("reset-password")]
    [EnableRateLimiting("passwordReset")]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordWithCodeRequest request)
    {
        await passwordReset.ResetAsync(request);
        return NoContent();
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        await auth.LogoutAsync();
        return NoContent();
    }

    [HttpGet("me")]
    public async Task<ActionResult<CurrentUserDto>> Me()
    {
        Response.Headers.CacheControl = "no-store";
        var user = await auth.CurrentAsync(User.FindFirstValue(ClaimTypes.NameIdentifier));
        return user is null ? Unauthorized() : user;
    }

    [HttpPost("change-password")]
    [Authorize(Policy = Policies.WireRoom)]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request)
    {
        await auth.ChangePasswordAsync(User.FindFirstValue(ClaimTypes.NameIdentifier)!, request);
        return NoContent();
    }
}
