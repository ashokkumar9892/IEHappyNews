using System.Security.Cryptography;
using System.Text;
using IEHappyNews.Core;
using IEHappyNews.Core.Dtos;
using IEHappyNews.Core.Entities;
using IEHappyNews.Core.Utilities;
using IEHappyNews.Infrastructure.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace IEHappyNews.Infrastructure.Services;

/// <summary>
/// One-time token required to create the first administrator of a website.
/// Configure Setup:Token (environment variable Setup__Token) in production; otherwise a random token
/// is generated at startup and written to the server log only.
/// </summary>
public class SetupTokenProvider
{
    public string Token { get; }
    public bool IsGenerated { get; }

    public SetupTokenProvider(IConfiguration config)
    {
        var configured = config["Setup:Token"];
        if (!string.IsNullOrWhiteSpace(configured) && configured.Length >= 12)
        {
            Token = configured;
        }
        else
        {
            Token = Convert.ToHexString(RandomNumberGenerator.GetBytes(12));
            IsGenerated = true;
        }
    }

    public bool Matches(string? candidate) =>
        candidate != null && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(candidate.Trim()), Encoding.UTF8.GetBytes(Token));
}

public class AuthService(
    AppDbContext db,
    ITenantContext tenant,
    UserManager<ApplicationUser> users,
    SignInManager<ApplicationUser> signIn,
    SetupTokenProvider setupToken,
    AuditService audit,
    ILogger<AuthService> logger)
{
    public const string GenericLoginError = "Invalid email or password.";
    private static readonly Lazy<string> DummyHash = new(() => new PasswordHasher<ApplicationUser>().HashPassword(new ApplicationUser(), Guid.NewGuid().ToString()));

    public async Task<bool> SetupRequiredAsync() =>
        !await db.UserSites.AnyAsync(u => u.Role == SiteRoles.Admin);

    public async Task<CurrentUserDto> SetupAsync(SetupRequest r)
    {
        if (!await SetupRequiredAsync()) throw new ForbiddenException("This website already has an administrator.");
        if (!setupToken.Matches(r.SetupToken)) throw new AppValidationException("setupToken", "The setup token is not correct.");
        var email = TextHelpers.CleanRequired(r.Email, 256, "email", "Email").ToLowerInvariant();
        var name = TextHelpers.CleanText(r.DisplayName, 100) ?? email;

        var user = await users.FindByEmailAsync(email);
        if (user is null)
        {
            user = new ApplicationUser { UserName = email, Email = email, DisplayName = name, EmailConfirmed = true, CreatedDate = DateTime.UtcNow };
            var result = await users.CreateAsync(user, r.Password ?? "");
            if (!result.Succeeded) throw new AppValidationException("password", string.Join(" ", result.Errors.Select(e => e.Description)));
        }
        else if (!await users.CheckPasswordAsync(user, r.Password ?? ""))
        {
            throw new AppValidationException("password", "This email already has an account. Enter its existing password.");
        }
        db.UserSites.Add(new UserSite { UserId = user.Id, Role = SiteRoles.Admin, CreatedDate = DateTime.UtcNow });
        audit.Log("Setup", "User", user.Id, $"First administrator {email} created");
        await db.SaveChangesAsync();
        await signIn.SignInAsync(user, isPersistent: false);
        return await DescribeAsync(user);
    }

    public async Task<CurrentUserDto> LoginAsync(LoginRequest r)
    {
        var email = r.Email?.Trim().ToLowerInvariant() ?? "";
        var user = email.Length == 0 ? null : await users.FindByEmailAsync(email);
        var membership = user is null ? null : await db.UserSites.AsNoTracking().FirstOrDefaultAsync(u => u.UserId == user.Id);
        if (user is null || membership is null || !user.IsActive)
        {
            // Spend comparable time to avoid revealing which accounts exist.
            users.PasswordHasher.VerifyHashedPassword(new ApplicationUser(), DummyHash.Value, r.Password ?? "");
            logger.LogInformation("Failed login for unknown or unauthorized account on site {SiteId}", tenant.SiteId);
            throw new AppValidationException("email", GenericLoginError);
        }
        var result = await signIn.PasswordSignInAsync(user, r.Password ?? "", r.RememberMe, lockoutOnFailure: true);
        if (result.IsLockedOut)
        {
            audit.Log("LockedOut", "User", user.Id, email);
            await db.SaveChangesAsync();
            throw new AppValidationException("email", "Too many failed attempts. This account is locked for 15 minutes.");
        }
        if (!result.Succeeded)
        {
            audit.Log("LoginFailed", "User", user.Id, email);
            await db.SaveChangesAsync();
            throw new AppValidationException("email", GenericLoginError);
        }
        user.LastLoginDate = DateTime.UtcNow;
        await users.UpdateAsync(user);
        db.AuditLogs.Add(new AuditLog { Action = "Login", EntityType = "User", EntityId = user.Id, UserId = user.Id, UserName = user.Email, CreatedDate = DateTime.UtcNow });
        await db.SaveChangesAsync();
        return await DescribeAsync(user);
    }

    public Task LogoutAsync() => signIn.SignOutAsync();

    public async Task<CurrentUserDto?> CurrentAsync(string? userId)
    {
        if (userId is null) return null;
        var user = await users.FindByIdAsync(userId);
        if (user is null || !user.IsActive) return null;
        if (!await db.UserSites.AnyAsync(u => u.UserId == userId)) return null;
        return await DescribeAsync(user);
    }

    private async Task<CurrentUserDto> DescribeAsync(ApplicationUser user)
    {
        var membership = await db.UserSites.AsNoTracking().FirstAsync(u => u.UserId == user.Id);
        var siteName = await db.SiteSettings.AsNoTracking().Select(s => s.WebsiteName).FirstOrDefaultAsync() ?? "";
        return new CurrentUserDto(user.Id, user.Email ?? "", user.DisplayName, membership.Role, siteName, membership.SiteId);
    }

    public async Task ChangePasswordAsync(string userId, ChangePasswordRequest r)
    {
        var user = await users.FindByIdAsync(userId) ?? throw new NotFoundException();
        var result = await users.ChangePasswordAsync(user, r.CurrentPassword ?? "", r.NewPassword ?? "");
        if (!result.Succeeded) throw new AppValidationException("newPassword", string.Join(" ", result.Errors.Select(e => e.Description)));
        audit.Log("ChangePassword", "User", user.Id);
        await db.SaveChangesAsync();
        await signIn.RefreshSignInAsync(user);
    }
}

/// <summary>Manages the administrators and editors of the current website.</summary>
public class UserAdminService(AppDbContext db, UserManager<ApplicationUser> users, ICurrentUser current, AuditService audit)
{
    public async Task<IReadOnlyList<SiteUserDto>> ListAsync()
    {
        var rows = await db.UserSites.AsNoTracking().Include(u => u.User).OrderBy(u => u.User!.Email).ToListAsync();
        var now = DateTimeOffset.UtcNow;
        return rows.Select(r => new SiteUserDto(r.UserId, r.User!.Email ?? "", r.User.DisplayName, r.Role, r.User.IsActive,
            r.User.LockoutEnd > now, r.User.LastLoginDate, r.CreatedDate)).ToList();
    }

    private static string ValidRole(string? role) =>
        SiteRoles.All.FirstOrDefault(r => string.Equals(r, role, StringComparison.OrdinalIgnoreCase))
        ?? throw new AppValidationException("role", "Choose Admin or Editor.");

    public async Task<SiteUserDto> CreateAsync(CreateUserRequest r)
    {
        var email = TextHelpers.CleanRequired(r.Email, 256, "email", "Email").ToLowerInvariant();
        if (!email.Contains('@')) throw new AppValidationException("email", "Enter a valid email address.");
        var role = ValidRole(r.Role);
        var user = await users.FindByEmailAsync(email);
        if (user is null)
        {
            user = new ApplicationUser
            {
                UserName = email, Email = email, EmailConfirmed = true, CreatedDate = DateTime.UtcNow,
                DisplayName = TextHelpers.CleanText(r.DisplayName, 100) ?? email
            };
            var result = await users.CreateAsync(user, r.Password ?? "");
            if (!result.Succeeded) throw new AppValidationException("password", string.Join(" ", result.Errors.Select(e => e.Description)));
        }
        else if (await db.UserSites.AnyAsync(u => u.UserId == user.Id))
        {
            throw new ConflictException("This person already has access to this website.");
        }
        db.UserSites.Add(new UserSite { UserId = user.Id, Role = role, CreatedDate = DateTime.UtcNow });
        audit.Log("GrantAccess", "User", user.Id, $"{email} as {role}");
        await db.SaveChangesAsync();
        return (await ListAsync()).First(u => u.UserId == user.Id);
    }

    public async Task<SiteUserDto> UpdateAsync(string userId, UpdateUserRequest r)
    {
        var membership = await db.UserSites.Include(u => u.User).FirstOrDefaultAsync(u => u.UserId == userId) ?? throw new NotFoundException("User not found.");
        var role = ValidRole(r.Role);
        if (userId == current.UserId && (role != SiteRoles.Admin || !r.IsActive))
            throw new AppValidationException("role", "You cannot remove your own administrator access.");
        membership.Role = role;
        // Account-level fields can only be changed for accounts that belong to this website alone (tenant safety).
        if (!await OtherSiteMembershipAsync(userId))
        {
            membership.User!.DisplayName = TextHelpers.CleanText(r.DisplayName, 100) ?? membership.User.DisplayName;
            membership.User.IsActive = r.IsActive;
            await users.UpdateSecurityStampAsync(membership.User);
        }
        audit.Log("UpdateAccess", "User", userId, $"{membership.User!.Email} as {role}");
        await db.SaveChangesAsync();
        return (await ListAsync()).First(u => u.UserId == userId);
    }

    public async Task ResetPasswordAsync(string userId, string? newPassword)
    {
        if (!await db.UserSites.AnyAsync(u => u.UserId == userId)) throw new NotFoundException("User not found.");
        if (await OtherSiteMembershipAsync(userId))
            throw new ForbiddenException("This account also manages another website; its owner must change the password.");
        var user = await users.FindByIdAsync(userId) ?? throw new NotFoundException("User not found.");
        var token = await users.GeneratePasswordResetTokenAsync(user);
        var result = await users.ResetPasswordAsync(user, token, newPassword ?? "");
        if (!result.Succeeded) throw new AppValidationException("password", string.Join(" ", result.Errors.Select(e => e.Description)));
        await users.SetLockoutEndDateAsync(user, null);
        audit.Log("ResetPassword", "User", userId, user.Email);
        await db.SaveChangesAsync();
    }

    public async Task RemoveAsync(string userId)
    {
        if (userId == current.UserId) throw new AppValidationException("userId", "You cannot remove yourself.");
        var membership = await db.UserSites.FirstOrDefaultAsync(u => u.UserId == userId) ?? throw new NotFoundException("User not found.");
        db.UserSites.Remove(membership);
        audit.Log("RevokeAccess", "User", userId);
        await db.SaveChangesAsync();
        var user = await users.FindByIdAsync(userId);
        if (user != null) await users.UpdateSecurityStampAsync(user);
    }

    private Task<bool> OtherSiteMembershipAsync(string userId) =>
        db.UserSites.IgnoreQueryFilters().AnyAsync(u => u.UserId == userId && u.SiteId != db.CurrentSiteId);
}
