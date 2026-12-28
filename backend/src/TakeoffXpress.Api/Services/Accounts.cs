using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TakeoffXpress.Api.Data;

namespace TakeoffXpress.Api.Services;

public class AccountSetup(UserManager<TakeoffUser> users)
{
    /// <summary>Creates the account, or gives an existing one a new password and ends its sessions. Returns the password, which is shown once and never stored.</summary>
    public async Task<string> SetPasswordAsync(string email, string name, UserRole role, string? password = null)
    {
        email = email.Trim().ToLowerInvariant();
        if (!Text.IsEmail(email)) throw new AppException("Enter a valid email address.");
        password ??= "Tx1-" + RandomNumberGenerator.GetString("abcdefghijkmnpqrstuvwxyzABCDEFGHJKLMNPQRSTUVWXYZ23456789", 16);
        if (await users.FindByEmailAsync(email) is not { } user)
        {
            Check(await users.CreateAsync(new TakeoffUser { UserName = email, Email = email, Name = Text.Cut(name, 100) ?? email, Role = role }, password));
            return password;
        }
        if (user.Role != role) throw new AppException("That email address already belongs to an account of the other kind.", 409);
        // Not a reset token: token providers belong to the newspaper's accounts in this host. A new password also ends the account's sign-ins.
        if (await users.HasPasswordAsync(user)) Check(await users.RemovePasswordAsync(user));
        Check(await users.AddPasswordAsync(user, password));
        Check(await users.SetLockoutEndDateAsync(user, null));
        return password;
    }

    private static void Check(IdentityResult r)
    {
        if (!r.Succeeded) throw new AppException(string.Join(" ", r.Errors.Select(e => e.Description)));
    }
}

/// <summary>Accounts and one supply house for trying it out. Development only, and only into an empty schema.</summary>
public static class DemoContent
{
    public const string AdminEmail = "admin@takeoffxpress.example", CheckerEmail = "checker@takeoffxpress.example", Password = "Demo-Password-1";

    public static async Task SeedAsync(IServiceProvider services)
    {
        var db = services.GetRequiredService<TakeoffDbContext>();
        if (await db.Users.AnyAsync() || await db.SupplyHouses.AnyAsync()) return;
        db.SupplyHouses.Add(new SupplyHouse { Name = "Example Electric Supply, Main St", Email = "quotes@supply.example", Senders = "@supply.example" });
        await db.SaveChangesAsync();
        var accounts = services.GetRequiredService<AccountSetup>();
        await accounts.SetPasswordAsync(AdminEmail, "Demo Admin", UserRole.Admin, Password);
        await accounts.SetPasswordAsync(CheckerEmail, "Demo Checker", UserRole.Checker, Password);
    }
}
