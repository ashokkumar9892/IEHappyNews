using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using TakeoffXpress.Api.Data;
using TakeoffXpress.Api.Services;

namespace TakeoffXpress.Api;

/// <summary>
/// TakeoffXpress runs inside the IE Happy News API (iehappynews-api), the way BidAggregator does, and keeps to itself: endpoints under
/// <c>/api/takeoff</c>, settings in the <c>TakeoffXpress</c> section (environment variables <c>TakeoffXpress__...</c>), tables in the
/// <c>takeoff</c> schema, and its own accounts and sign-in cookie. Without its settings it adds nothing, and a problem in it never stops the host.
/// </summary>
public static class TakeoffXpressModule
{
    public const string Section = "TakeoffXpress", Scheme = "TakeoffXpress";
    public static readonly PathString BasePath = "/api/takeoff";

    private sealed class Marker { public bool Enabled { get; init; } }

    public static bool AddTakeoffXpress(this WebApplicationBuilder builder)
    {
        var root = builder.Configuration;
        var config = new TakeoffConfig(root.GetSection(Section));
        var services = builder.Services;
        var env = builder.Environment;
        string? problem = null;
        try { _ = new TakeoffSettings(config); }
        catch (InvalidOperationException e) { problem = e.Message; }
        var connection = config.GetConnectionString("DefaultConnection") is { Length: > 0 } own ? own : root.GetConnectionString("DefaultConnection");
        if (problem is null && string.IsNullOrWhiteSpace(connection)) problem = "no database connection string is set";

        // The library's controllers are found automatically; remove them when TakeoffXpress is off.
        var assembly = typeof(TakeoffXpressModule).Assembly;
        services.AddControllers().ConfigureApplicationPartManager(m =>
        {
            var parts = m.ApplicationParts.Where(p => p is AssemblyPart a && a.Assembly == assembly).ToList();
            if (problem is not null) foreach (var p in parts) m.ApplicationParts.Remove(p);
            else if (parts.Count == 0) m.ApplicationParts.Add(new AssemblyPart(assembly));
        });
        services.AddSingleton(new Marker { Enabled = problem is null });
        if (problem is not null)
        {
            Console.WriteLine($"TakeoffXpress is off: {problem}");
            return false;
        }

        services.AddSingleton(config);
        services.AddDbContext<TakeoffDbContext>(o => o.UseSqlServer(connection, sql => sql.CommandTimeout(60).MigrationsHistoryTable("__EFMigrationsHistory", TakeoffDbContext.Schema)));
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<TakeoffSettings>();
        services.AddSingleton(new PlanStore(config["Storage:PlansPath"] is { Length: > 0 } folder ? folder : Path.Combine(env.ContentRootPath, "App_Data", "takeoffxpress", "plans")));
        AddCounters(services, config, root, env);
        if (!string.IsNullOrWhiteSpace(config["Email:Host"])) services.AddSingleton<ITakeoffMailSender, SmtpMailSender>();
        else if (env.IsDevelopment() || config.GetValue("Email:SaveToFolder", false))
            services.AddSingleton<ITakeoffMailSender>(new FolderMailSender(config["Email:Folder"] is { Length: > 0 } outbox ? outbox : Path.Combine(env.ContentRootPath, "App_Data", "takeoffxpress", "outbox")));
        else services.AddSingleton<ITakeoffMailSender, NoMailServer>();
        services.AddScoped<IntakeService>();
        services.AddScoped<JobService>();
        services.AddScoped<PipelineService>();
        services.AddScoped<AccountSetup>();
        services.AddScoped<CurrentUser>();
        services.AddHostedService<PipelineWorker>();
        services.AddHttpContextAccessor();

        // IdentityOptions are shared with the newspaper's accounts, so its password and lockout rules apply, and no token providers are added.
        services.AddIdentityCore<TakeoffUser>().AddEntityFrameworkStores<TakeoffDbContext>();
        services.AddScoped<SignInManager<TakeoffUser>, TakeoffSignInManager>();
        services.TryAddScoped<IUserConfirmation<TakeoffUser>, DefaultUserConfirmation<TakeoffUser>>();
        services.AddAuthentication().AddCookie(Scheme, o =>
        {
            o.Cookie.Name = ".TakeoffXpress.Auth";
            o.Cookie.HttpOnly = true;
            o.Cookie.SameSite = SameSiteMode.Strict;
            o.Cookie.SecurePolicy = env.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
            o.ExpireTimeSpan = TimeSpan.FromHours(12);
            o.Events.OnRedirectToLogin = ctx => { ctx.Response.StatusCode = 401; return Task.CompletedTask; };
            o.Events.OnRedirectToAccessDenied = ctx => { ctx.Response.StatusCode = 403; return Task.CompletedTask; };
        });
        services.AddScoped<IAuthorizationHandler, StaffHandler>();
        var policies = services.AddAuthorizationBuilder();
        foreach (var (name, role) in new (string, UserRole?)[] { (Policies.Staff, null), (Policies.Admin, UserRole.Admin), (Policies.Checker, UserRole.Checker) })
            policies.AddPolicy(name, p => p.AddAuthenticationSchemes(Scheme).RequireAuthenticatedUser().AddRequirements(new StaffRequirement(role)));
        services.AddExceptionHandler<TakeoffExceptionHandler>();
        return true;
    }

    private static void AddCounters(IServiceCollection services, TakeoffConfig config, IConfiguration root, IHostEnvironment env)
    {
        string? Get(string key) => config[key] is { Length: > 0 } v ? v : null;
        // Claude can use the key this host already has for BidAggregator.
        var claude = Get("Anthropic:ApiKey") ?? (root["BidAggregator:Anthropic:ApiKey"] is { Length: > 0 } shared ? shared : null);
        if (env.IsDevelopment() && config.GetValue("Counters:Demo", false) && claude is null && Get("OpenAI:ApiKey") is null && Get("Gemini:ApiKey") is null)
        {
            for (var i = 1; i <= Comparison.Programs; i++) services.AddSingleton<IPlanCounter>(new DemoCounter(i));
            return;
        }
        var http = new HttpClient(HttpCounter.Handler()) { Timeout = TimeSpan.FromMinutes(20) };
        services.AddSingleton<IPlanCounter>(new ClaudeCounter(claude, Get("Anthropic:Model")));
        services.AddSingleton<IPlanCounter>(new OpenAiCounter(http, Get("OpenAI:ApiKey"), Get("OpenAI:Model")));
        services.AddSingleton<IPlanCounter>(new GeminiCounter(http, Get("Gemini:ApiKey"), Get("Gemini:Model")));
    }

    /// <summary>For /api/takeoff requests, the signed-in user is TakeoffXpress's account, never another application's. Goes between UseAuthentication and UseAuthorization.</summary>
    public static IApplicationBuilder UseTakeoffXpress(this IApplicationBuilder app)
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
                return Task.CompletedTask;
            });
            await next(ctx);
        }));
    }

    /// <summary>Creates or updates the tables when the settings ask for it. Never throws.</summary>
    public static async Task InitializeTakeoffXpressAsync(this IServiceProvider services, IHostEnvironment env, ILogger logger)
    {
        if (services.GetService<Marker>()?.Enabled != true) return;
        try
        {
            using var scope = services.CreateScope();
            var config = scope.ServiceProvider.GetRequiredService<TakeoffConfig>();
            if (config.GetValue("Database:ApplyMigrationsOnStartup", false)) await scope.ServiceProvider.GetRequiredService<TakeoffDbContext>().Database.MigrateAsync();
            if (env.IsDevelopment() && config.GetValue("Seed:DemoContent", false)) await DemoContent.SeedAsync(scope.ServiceProvider);
        }
        catch (Exception e)
        {
            logger.LogError(e, "TakeoffXpress could not prepare its database; the other applications are not affected");
        }
    }

    /// <summary>Command line: <c>takeoff-create-admin email</c> creates an administrator, or gives one a new password. Returns null for any other command.</summary>
    public static async Task<string?> RunTakeoffXpressCommandAsync(this IServiceProvider services, string[] args)
    {
        if (args is not ["takeoff-create-admin", var email]) return null;
        if (services.GetService<Marker>()?.Enabled != true) return "TakeoffXpress is off: its settings (TakeoffXpress__App__PublicUrl and the others) are missing.";
        using var scope = services.CreateScope();
        return $"TakeoffXpress password for {email}: {await scope.ServiceProvider.GetRequiredService<AccountSetup>().SetPasswordAsync(email, email, UserRole.Admin)}";
    }
}

/// <summary>Signs in with TakeoffXpress's own cookie.</summary>
public sealed class TakeoffSignInManager : SignInManager<TakeoffUser>
{
    public TakeoffSignInManager(UserManager<TakeoffUser> users, IHttpContextAccessor http, IUserClaimsPrincipalFactory<TakeoffUser> claims, IOptions<IdentityOptions> options,
        ILogger<SignInManager<TakeoffUser>> logger, IAuthenticationSchemeProvider schemes, IUserConfirmation<TakeoffUser> confirmation) : base(users, http, claims, options, logger, schemes, confirmation)
    {
        AuthenticationScheme = TakeoffXpressModule.Scheme;
    }

    public override async Task<bool> CanSignInAsync(TakeoffUser user) => user.IsActive && await base.CanSignInAsync(user);
}
