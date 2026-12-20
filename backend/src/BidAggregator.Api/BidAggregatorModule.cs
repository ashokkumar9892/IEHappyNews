using System.Security.Claims;
using BidAggregator.Api.Data;
using BidAggregator.Api.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;

namespace BidAggregator.Api;

/// <summary>
/// BidAggregator runs inside the IE Happy News API (iehappynews-api) but keeps to itself:
/// <list type="bullet">
/// <item>its endpoints are all under <c>/api/bid</c>, and the newspaper's site lookup skips them;</item>
/// <item>its settings are all in the <c>BidAggregator</c> section (environment variables <c>BidAggregator__...</c>);</item>
/// <item>its accounts, tables (schema <c>bidagg</c>) and sign-in cookie are its own, so a newspaper sign-in never counts here and the reverse;</item>
/// <item>without its settings it adds nothing at all, and a problem in it never stops the newspaper from starting.</item>
/// </list>
/// </summary>
public static class BidAggregatorModule
{
    public const string Section = "BidAggregator";
    public const string Scheme = "BidAggregator";
    public static readonly PathString BasePath = "/api/bid";

    private sealed class Marker { public bool Enabled { get; init; } }

    /// <summary>Adds BidAggregator's services. Returns false, adding none, when its settings are missing or incomplete.</summary>
    public static bool AddBidAggregator(this WebApplicationBuilder builder)
    {
        var config = new BidAggregatorConfig(builder.Configuration.GetSection(Section));
        var services = builder.Services;
        var env = builder.Environment;
        string? problem = null;
        if (string.IsNullOrWhiteSpace(config["App:Secret"])) problem = $"no {Section}:App:Secret is set";
        else
        {
            try { _ = new AppSettings(config); }
            catch (InvalidOperationException e) { problem = e.Message; }
        }
        var connection = config.GetConnectionString("DefaultConnection") is { Length: > 0 } own ? own : builder.Configuration.GetConnectionString("DefaultConnection");
        if (problem is null && string.IsNullOrWhiteSpace(connection)) problem = "no database connection string is set";

        // The library's controllers are found automatically; remove them when BidAggregator is off.
        var assembly = typeof(BidAggregatorModule).Assembly;
        services.AddControllers().ConfigureApplicationPartManager(m =>
        {
            var parts = m.ApplicationParts.Where(p => p is AssemblyPart a && a.Assembly == assembly).ToList();
            if (problem is not null) foreach (var p in parts) m.ApplicationParts.Remove(p);
            else if (parts.Count == 0) m.ApplicationParts.Add(new AssemblyPart(assembly));
        });
        services.AddSingleton(new Marker { Enabled = problem is null });
        if (problem is not null)
        {
            Console.WriteLine($"BidAggregator is off: {problem}.");
            return false;
        }

        services.AddSingleton(config);
        services.AddDbContext<AppDbContext>(o => o.UseSqlServer(connection, sql => sql.CommandTimeout(60).MigrationsHistoryTable("__EFMigrationsHistory", AppDbContext.Schema)));
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<AppSettings>();
        services.AddSingleton<LinkTokens>();
        services.AddSingleton<NoticeComposer>();
        services.AddSingleton<IReplyClassifier, ClaudeReplyClassifier>();
        if (!string.IsNullOrWhiteSpace(config["Email:Host"])) services.AddSingleton<IMailSender, SmtpMailSender>();
        else if (env.IsDevelopment() || config.GetValue("Email:SaveToFolder", false))
            // Nothing is sent: messages are saved as .eml files, for testing before the mail service is set up.
            services.AddSingleton<IMailSender>(new FolderMailSender(config["Email:Folder"] is { Length: > 0 } folder ? folder : Path.Combine(env.ContentRootPath, "App_Data", "bidaggregator-outbox")));
        else services.AddSingleton<IMailSender, NoMailServer>();
        services.AddScoped<CobidImporter>();
        services.AddScoped<OutreachService>();
        services.AddScoped<AnswerService>();
        services.AddScoped<ReplyService>();
        services.AddScoped<ReportService>();
        services.AddScoped<OrderService>();
        services.AddScoped<AccountSetup>();
        services.AddScoped<CurrentUser>();
        services.AddHostedService<OutreachWorker>();
        services.AddHttpContextAccessor();

        // Accounts. IdentityOptions are shared with the newspaper's accounts, so none are set here: the newspaper's password and
        // lockout rules apply (BidAggregator's generated passwords meet them). No token providers either: adding them would
        // replace the newspaper's, and BidAggregator needs none.
        services.AddIdentityCore<AppUser>().AddEntityFrameworkStores<AppDbContext>();
        services.AddScoped<SignInManager<AppUser>, BidAggregatorSignInManager>();
        services.TryAddScoped<IUserConfirmation<AppUser>, DefaultUserConfirmation<AppUser>>();
        var secure = env.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
        services.AddAuthentication().AddCookie(Scheme, o =>
        {
            o.Cookie.Name = ".BidAgg.Auth";
            o.Cookie.HttpOnly = true;
            o.Cookie.SameSite = SameSiteMode.Strict;
            o.Cookie.SecurePolicy = secure;
            o.ExpireTimeSpan = TimeSpan.FromHours(12);
            o.Events.OnRedirectToLogin = ctx => { ctx.Response.StatusCode = 401; return Task.CompletedTask; };
            o.Events.OnRedirectToAccessDenied = ctx => { ctx.Response.StatusCode = 403; return Task.CompletedTask; };
        });
        services.AddScoped<IAuthorizationHandler, RoleHandler>();
        services.AddAuthorizationBuilder()
            .AddPolicy(Policies.Admin, p => p.AddAuthenticationSchemes(Scheme).RequireAuthenticatedUser().AddRequirements(new RoleRequirement(admin: true)))
            .AddPolicy(Policies.PlanRoom, p => p.AddAuthenticationSchemes(Scheme).RequireAuthenticatedUser().AddRequirements(new RoleRequirement(admin: false)));
        // Registered before the newspaper's handler, and only answers for /api/bid.
        services.AddExceptionHandler<GlobalExceptionHandler>();
        return true;
    }

    /// <summary>
    /// For /api/bid requests: the signed-in user is BidAggregator's account, never a newspaper account. Goes after UseAuthentication
    /// and before UseAuthorization. Does nothing when BidAggregator is off.
    /// </summary>
    public static IApplicationBuilder UseBidAggregator(this IApplicationBuilder app)
    {
        var enabled = app.ApplicationServices.GetService<Marker>()?.Enabled == true;
        return app.UseWhen(ctx => ctx.Request.Path.StartsWithSegments(BasePath), branch => branch.Use(async (ctx, next) =>
        {
            if (!enabled)
            {
                ctx.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }
            var result = await ctx.AuthenticateAsync(Scheme);
            ctx.User = result.Succeeded ? result.Principal : new ClaimsPrincipal(new ClaimsIdentity());
            ctx.Response.OnStarting(() =>
            {
                ctx.Response.Headers.CacheControl = "no-store";
                // Answer links carry their token in the address.
                ctx.Response.Headers["Referrer-Policy"] = "no-referrer";
                return Task.CompletedTask;
            });
            await next(ctx);
        }));
    }

    /// <summary>Creates or updates BidAggregator's tables when its settings ask for it, and adds demo content in Development. Never throws.</summary>
    public static async Task InitializeBidAggregatorAsync(this IServiceProvider services, IHostEnvironment env, ILogger logger)
    {
        if (services.GetService<Marker>()?.Enabled != true) return;
        try
        {
            using var scope = services.CreateScope();
            var config = scope.ServiceProvider.GetRequiredService<BidAggregatorConfig>();
            if (config.GetValue("Database:ApplyMigrationsOnStartup", false)) await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
            if (env.IsDevelopment() && config.GetValue("Seed:DemoContent", false)) await DemoContent.SeedAsync(scope.ServiceProvider);
        }
        catch (Exception e)
        {
            logger.LogError(e, "BidAggregator could not prepare its database; the newspaper is not affected");
        }
    }

    /// <summary>Command line: <c>bidagg-create-admin email</c> creates an administrator, or gives one a new password. Returns null for any other command.</summary>
    public static async Task<string?> RunBidAggregatorCommandAsync(this IServiceProvider services, string[] args)
    {
        if (args is not ["bidagg-create-admin", var email]) return null;
        if (services.GetService<Marker>()?.Enabled != true) return "BidAggregator is off: its settings (BidAggregator__App__Secret and the others) are missing.";
        using var scope = services.CreateScope();
        return $"BidAggregator password for {email}: {await scope.ServiceProvider.GetRequiredService<AccountSetup>().SetPasswordAsync(email, null, "command-line")}";
    }
}

/// <summary>Signs in with BidAggregator's own cookie instead of the newspaper's.</summary>
public sealed class BidAggregatorSignInManager : SignInManager<AppUser>
{
    public BidAggregatorSignInManager(UserManager<AppUser> users, IHttpContextAccessor http, IUserClaimsPrincipalFactory<AppUser> claims,
        IOptions<IdentityOptions> options, ILogger<SignInManager<AppUser>> logger, IAuthenticationSchemeProvider schemes, IUserConfirmation<AppUser> confirmation)
        : base(users, http, claims, options, logger, schemes, confirmation)
    {
        AuthenticationScheme = BidAggregatorModule.Scheme;
    }
}

/// <summary>BidAggregator's settings: the "BidAggregator" section, read as if it were the whole configuration.</summary>
public sealed class BidAggregatorConfig(IConfiguration section) : IConfiguration
{
    public string? this[string key] { get => section[key]; set => section[key] = value; }
    public IConfigurationSection GetSection(string key) => section.GetSection(key);
    public IEnumerable<IConfigurationSection> GetChildren() => section.GetChildren();
    public IChangeToken GetReloadToken() => section.GetReloadToken();
}

/// <summary>In production without a mail server: every send fails, so notices stay unsent and are retried once one is set.</summary>
public sealed class NoMailServer : IMailSender
{
    public Task SendAsync(Mail mail, CancellationToken ct) =>
        throw new InvalidOperationException("No mail server: set BidAggregator__Email__Host (or BidAggregator__Email__SaveToFolder=true to test).");
}
