using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using TakeoffXpress.Api.Data;
using TakeoffXpress.Api.Services;

namespace TakeoffXpress.Api.Controllers;

public record SignInRequest(string Email, string Password);
public record ChangePasswordRequest(string CurrentPassword, string NewPassword);

[ApiController, Route("api/takeoff/auth"), AllowAnonymous, ApiExplorerSettings(IgnoreApi = true)]
public class TakeoffAuthController(SignInManager<TakeoffUser> signIn, CurrentUser current, IAntiforgery antiforgery) : ControllerBase
{
    /// <summary>The website calls this before its first change, and again after signing in.</summary>
    [HttpGet("csrf")]
    public IActionResult Csrf()
    {
        Response.Cookies.Append("XSRF-TOKEN", antiforgery.GetAndStoreTokens(HttpContext).RequestToken!,
            new CookieOptions { HttpOnly = false, Secure = Request.IsHttps, SameSite = SameSiteMode.Strict, Path = "/" });
        return NoContent();
    }

    [HttpGet("me")]
    public async Task<IActionResult> Me() => await current.GetAsync() is { } u ? Ok(new { u.Email, u.Name, u.Role }) : Unauthorized();

    [HttpPost("login"), ValidateCsrf, EnableRateLimiting("login")]
    public async Task<IActionResult> Login(SignInRequest r)
    {
        var result = await signIn.PasswordSignInAsync(r.Email.Trim(), r.Password, isPersistent: false, lockoutOnFailure: true);
        return result.Succeeded ? NoContent() : Problem(statusCode: 400, title: "The email address or password is not right. After several tries the account locks for 15 minutes.");
    }

    /// <summary>Your own password. The account's other sign-ins end; this one goes on.</summary>
    [HttpPost("password"), ValidateCsrf, EnableRateLimiting("login")]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest r)
    {
        var user = await current.RequireAsync();
        var result = await signIn.UserManager.ChangePasswordAsync(user, r.CurrentPassword, r.NewPassword);
        if (!result.Succeeded)
            return Problem(statusCode: 400, title: result.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.PasswordMismatch))
                ? "The current password is not right." : string.Join(" ", result.Errors.Select(e => e.Description)));
        await signIn.RefreshSignInAsync(user);
        return NoContent();
    }

    [HttpPost("logout"), ValidateCsrf]
    public async Task<IActionResult> Logout()
    {
        await signIn.SignOutAsync();
        return NoContent();
    }
}

/// <summary>Postmark's inbound-email webhook. Basic auth, any user name, password App:WebhookPassword.</summary>
[ApiController, Route("api/takeoff/webhooks/postmark"), AllowAnonymous, ApiExplorerSettings(IgnoreApi = true)]
public class InboundMailController(TakeoffSettings settings, IntakeService intake) : ControllerBase
{
    // Read by hand, after the password: a stranger must not be able to make the server take in 60 MB.
    [HttpPost, RequestSizeLimit(60_000_000)]
    public async Task<IActionResult> Post(CancellationToken ct)
    {
        if (!Authorized()) return Unauthorized();
        JsonDocument doc;
        try { doc = await JsonDocument.ParseAsync(Request.Body, cancellationToken: ct); }
        catch (JsonException) { return BadRequest(); }
        using (doc)
        {
            var e = doc.RootElement;
            static string? Str(JsonElement x, string name) => x.ValueKind == JsonValueKind.Object && x.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
            static IEnumerable<JsonElement> List(JsonElement x, string name) => x.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Array ? v.EnumerateArray() : [];
            var from = e.ValueKind == JsonValueKind.Object && e.TryGetProperty("FromFull", out var full) ? Str(full, "Email") : null;
            if (from is null || Str(e, "MessageID") is not { Length: > 0 and <= 200 } id) return BadRequest();

            var files = new List<IncomingFile>();
            foreach (var a in List(e, "Attachments"))
                if (a.TryGetProperty("Content", out var content) && content.TryGetBytesFromBase64(out var bytes)) files.Add(new IncomingFile(Str(a, "Name") ?? "attachment", bytes));
            // Postmark reports the sender check in this header. Anything but a pass waits for a person.
            var verified = List(e, "Headers").Any(h => "Received-SPF".Equals(Str(h, "Name"), StringComparison.OrdinalIgnoreCase) && Str(h, "Value")?.TrimStart().StartsWith("pass", StringComparison.OrdinalIgnoreCase) == true);
            await intake.ReceiveAsync(new IncomingMail(id, from.Trim(), Str(e, "Subject") ?? "", Str(e, "TextBody") ?? "", verified, files), ct);
        }
        return Ok();
    }

    private bool Authorized()
    {
        var header = Request.Headers.Authorization.ToString();
        if (settings.WebhookPassword is null || !header.StartsWith("Basic ", StringComparison.OrdinalIgnoreCase)) return false;
        Span<byte> buffer = stackalloc byte[1024];
        if (!Convert.TryFromBase64String(header[6..].Trim(), buffer, out var length)) return false;
        var credentials = Encoding.UTF8.GetString(buffer[..length]);
        return Text.Same(credentials[(credentials.IndexOf(':') + 1)..], settings.WebhookPassword);
    }
}

public record SupplyHouseRequest(string Name, string Email, string? Senders, decimal FeePercent, decimal CheckerSharePercent, bool IsActive);
public record AccountRequest(string Email, string Name, UserRole Role);
public record ActiveRequest(bool IsActive);
public record MaterialRequest(string Description, string? Unit, decimal OrderMultiple);
public record RecipePart(int MaterialId, decimal Quantity);

/// <summary>Supply houses and accounts, for administrators; recipes, for everyone on staff.</summary>
[ApiController, Route("api/takeoff"), Authorize(Policy = Policies.Staff), ValidateCsrf, ApiExplorerSettings(IgnoreApi = true)]
public class SetupController(TakeoffDbContext db, AccountSetup accounts, CurrentUser current, TakeoffSettings settings, IEnumerable<IPlanCounter> counters) : ControllerBase
{
    [HttpGet("supply-houses")]
    public async Task<IActionResult> SupplyHouses(CancellationToken ct)
    {
        var all = await db.SupplyHouses.AsNoTracking().OrderBy(h => h.Name).ToListAsync(ct);
        return (await current.RequireAsync()).Role == UserRole.Admin ? Ok(all) : Ok(all.Select(h => new { h.Id, h.Name, h.IsActive }));
    }

    [HttpPost("supply-houses"), Authorize(Policy = Policies.Admin)]
    public Task<IActionResult> AddSupplyHouse(SupplyHouseRequest r, CancellationToken ct) => SaveSupplyHouse(null, r, ct);

    [HttpPut("supply-houses/{id:int}"), Authorize(Policy = Policies.Admin)]
    public Task<IActionResult> UpdateSupplyHouse(int id, SupplyHouseRequest r, CancellationToken ct) => SaveSupplyHouse(id, r, ct);

    private async Task<IActionResult> SaveSupplyHouse(int? id, SupplyHouseRequest r, CancellationToken ct)
    {
        var h = id is null ? new SupplyHouse() : await db.SupplyHouses.FindAsync([id], ct) ?? throw new AppException("Supply house not found.", 404);
        h.Name = Text.Cut(r.Name, 150) ?? throw new AppException("Enter a name.");
        h.Email = Text.IsEmail(r.Email.Trim()) ? r.Email.Trim() : throw new AppException("Enter a valid email address.");
        var senders = (r.Senders ?? "").Split([',', ';', '\n', ' '], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (senders.FirstOrDefault(s => !Text.IsEmail(s.StartsWith('@') ? "x" + s : s)) is { } bad) throw new AppException($"\"{bad}\" is not an email address or an @domain.");
        h.Senders = string.Join(", ", senders);
        if (h.Senders.Length > 2000) throw new AppException("That is too many senders. Use the @domain instead.");
        if (r.FeePercent is < 0 or > 100 || r.CheckerSharePercent is < 0 or > 100) throw new AppException("Percentages go from 0 to 100.");
        (h.FeePercent, h.CheckerSharePercent, h.IsActive) = (r.FeePercent, r.CheckerSharePercent, r.IsActive);
        if (await db.SupplyHouses.AnyAsync(x => x.Name == h.Name && x.Id != h.Id, ct)) throw new AppException("There is already a supply house with that name.");
        if (id is null) db.SupplyHouses.Add(h);
        await db.SaveChangesAsync(ct);
        return Ok(h);
    }

    [HttpGet("accounts"), Authorize(Policy = Policies.Admin)]
    public async Task<IActionResult> Accounts(CancellationToken ct) => Ok(await db.Users.AsNoTracking().OrderBy(u => u.Name).Select(u => new { u.Id, u.Email, u.Name, u.Role, u.IsActive }).ToListAsync(ct));

    /// <summary>A new account, or a new password for an existing one. The password is shown this once.</summary>
    [HttpPost("accounts"), Authorize(Policy = Policies.Admin)]
    public async Task<IActionResult> AddAccount(AccountRequest r) => Ok(new { Password = await accounts.SetPasswordAsync(r.Email, r.Name, r.Role) });

    [HttpPut("accounts/{id}/active"), Authorize(Policy = Policies.Admin)]
    public async Task<IActionResult> SetActive(string id, ActiveRequest r, CancellationToken ct)
    {
        if (id == (await current.RequireAsync()).Id) throw new AppException("You cannot switch off your own account.");
        return await db.Users.Where(u => u.Id == id).ExecuteUpdateAsync(s => s.SetProperty(u => u.IsActive, r.IsActive), ct) == 1 ? NoContent() : NotFound();
    }

    /// <summary>What is and is not set up yet.</summary>
    [HttpGet("setup"), Authorize(Policy = Policies.Admin)]
    public IActionResult Setup() => Ok(new { settings.InboundAddress, MailWebhook = settings.WebhookPassword is not null, Counters = counters.Select(c => new { c.Name, c.Model, c.IsConfigured }) });

    [HttpGet("catalog")]
    public async Task<IActionResult> GetCatalog(CancellationToken ct) => Ok(new
    {
        Devices = await db.Devices.AsNoTracking().OrderBy(d => d.Sort).ToListAsync(ct), Materials = await db.Materials.AsNoTracking().OrderBy(m => m.Id).ToListAsync(ct),
        Recipes = await db.Recipes.AsNoTracking().OrderBy(r => r.MaterialId).ToListAsync(ct)
    });

    [HttpPost("materials")]
    public Task<IActionResult> AddMaterial(MaterialRequest r, CancellationToken ct) => SaveMaterial(null, r, ct);

    [HttpPut("materials/{id:int}")]
    public Task<IActionResult> UpdateMaterial(int id, MaterialRequest r, CancellationToken ct) => SaveMaterial(id, r, ct);

    private async Task<IActionResult> SaveMaterial(int? id, MaterialRequest r, CancellationToken ct)
    {
        var m = id is null ? new Material() : await db.Materials.FindAsync([id], ct) ?? throw new AppException("Material not found.", 404);
        if (r.OrderMultiple is < 0.01m or > 100_000) throw new AppException("\"Sold by\" must be more than zero.");
        (m.Description, m.Unit, m.OrderMultiple) = (Text.Cut(r.Description, 200) ?? throw new AppException("Describe the material."), Text.Cut(r.Unit, 10) ?? "ea", r.OrderMultiple);
        if (id is null) db.Materials.Add(m);
        await db.SaveChangesAsync(ct);
        return Ok(m);
    }

    /// <summary>Applies to jobs from their next change on. Lists already approved stay as they were.</summary>
    [HttpPut("recipes/{device}")]
    public async Task<IActionResult> SaveRecipe(string device, List<RecipePart> parts, CancellationToken ct)
    {
        if (device == Catalog.Other || !await db.Devices.AnyAsync(d => d.Code == device, ct)) throw new AppException("Device not found.", 404);
        if (parts.Any(p => p.Quantity is <= 0 or > 10_000) || parts.DistinctBy(p => p.MaterialId).Count() != parts.Count) throw new AppException("List each material once, with a number above zero.");
        var ids = parts.Select(p => p.MaterialId).ToList();
        if (await db.Materials.CountAsync(m => ids.Contains(m.Id), ct) != ids.Count) throw new AppException("Material not found.", 404);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Recipes.Where(x => x.DeviceCode == device).ExecuteDeleteAsync(ct);
        db.Recipes.AddRange(parts.Select(p => new RecipeLine { DeviceCode = device, MaterialId = p.MaterialId, Quantity = p.Quantity }));
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }
}
