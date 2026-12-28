using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using BidAggregatorModule = BidAggregator.Api.BidAggregatorModule;
using TakeoffXpressModule = TakeoffXpress.Api.TakeoffXpressModule;
using IEHappyNews.Api.Infrastructure;
using IEHappyNews.Core;
using IEHappyNews.Core.Entities;
using IEHappyNews.Infrastructure;
using IEHappyNews.Infrastructure.Data;
using IEHappyNews.Infrastructure.Provisioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Serilog;

Log.Logger = new LoggerConfiguration().WriteTo.Console().CreateBootstrapLogger();

try
{
    // ---- Command line: copy this application's data into its own schema in a shared database, then exit ----
    // Run it through database/move-to-shared-database.ps1, which asks for the passwords and passes them in environment variables.
    if (args.Length > 0 && args[0] == "move-to-shared-database")
    {
        static string Need(string name) => Environment.GetEnvironmentVariable(name) is { Length: > 0 } v ? v : throw new InvalidOperationException($"{name} is not set.");
        var moved = await SharedDatabaseMover.MoveAsync(Need("IEHN_MOVE_SOURCE"), Need("IEHN_MOVE_TARGET"), Need("IEHN_MOVE_SCHEMA"),
            Environment.GetEnvironmentVariable("IEHN_MOVE_APP_USER"), Environment.GetEnvironmentVariable("IEHN_MOVE_APP_PASSWORD"));
        foreach (var (table, rows) in moved.Tables) Console.WriteLine($"  {table,-28}{rows,8} rows");
        Console.WriteLine($"Done: {moved.Tables.Count} tables, {moved.Tables.Sum(t => t.Rows)} rows copied and checked.");
        return 0;
    }

    var builder = WebApplication.CreateBuilder(args);
    builder.Host.UseSerilog((ctx, services, cfg) => cfg
        .ReadFrom.Configuration(ctx.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext()
        .WriteTo.Console()
        .WriteTo.File(Path.Combine(ctx.HostingEnvironment.ContentRootPath, "logs", "iehappynews-.log"),
            rollingInterval: RollingInterval.Day, retainedFileCountLimit: 30));

    var config = builder.Configuration;
    var env = builder.Environment;

    builder.Services.AddInfrastructure(config, env.ContentRootPath);
    builder.Services.AddHttpContextAccessor();
    builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>();

    // ---- BidAggregator (a separate product, hosted here under /api/bid with its own accounts and tables). Off without its settings. ----
    BidAggregatorModule.AddBidAggregator(builder);
    // ---- TakeoffXpress: the same arrangement, under /api/takeoff. ----
    TakeoffXpressModule.AddTakeoffXpress(builder);

    // ---- Data protection (auth cookies, antiforgery, submission tokens) survives restarts ----
    var keysPath = config["DataProtection:KeysPath"];
    if (string.IsNullOrWhiteSpace(keysPath)) keysPath = Path.Combine(env.ContentRootPath, "App_Data", "keys");
    builder.Services.AddDataProtection().SetApplicationName("IEHappyNews").PersistKeysToFileSystem(Directory.CreateDirectory(keysPath));

    // ---- Identity ----
    builder.Services.AddIdentity<ApplicationUser, IdentityRole>(o =>
        {
            o.Password.RequiredLength = 10;
            o.Password.RequireDigit = true;
            o.Password.RequireLowercase = true;
            o.Password.RequireUppercase = true;
            o.Password.RequireNonAlphanumeric = false;
            o.Lockout.AllowedForNewUsers = true;
            o.Lockout.MaxFailedAccessAttempts = 5;
            o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            o.User.RequireUniqueEmail = true;
        })
        .AddEntityFrameworkStores<AppDbContext>()
        .AddDefaultTokenProviders();
    builder.Services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.FromMinutes(5));
    builder.Services.ConfigureApplicationCookie(o =>
    {
        o.Cookie.Name = ".IEHN.Auth";
        o.Cookie.HttpOnly = true;
        o.Cookie.SameSite = SameSiteMode.Strict;
        o.Cookie.SecurePolicy = env.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
        o.ExpireTimeSpan = TimeSpan.FromHours(12);
        o.SlidingExpiration = true;
        o.Events.OnRedirectToLogin = ctx => { ctx.Response.StatusCode = 401; return Task.CompletedTask; };
        o.Events.OnRedirectToAccessDenied = ctx => { ctx.Response.StatusCode = 403; return Task.CompletedTask; };
    });
    builder.Services.AddAntiforgery(o =>
    {
        o.HeaderName = "X-XSRF-TOKEN";
        o.Cookie.Name = ".IEHN.Antiforgery";
        o.Cookie.SameSite = SameSiteMode.Strict;
        o.Cookie.SecurePolicy = env.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
    });

    builder.Services.AddAuthorizationBuilder()
        .AddPolicy(Policies.WireRoom, p => p.RequireAuthenticatedUser().AddRequirements(new SiteMemberRequirement(null)))
        .AddPolicy(Policies.SiteAdmin, p => p.RequireAuthenticatedUser().AddRequirements(new SiteMemberRequirement(SiteRoles.Admin)));
    builder.Services.AddScoped<IAuthorizationHandler, SiteMemberHandler>();

    // ---- Rate limiting (per client IP) ----
    static string ClientKey(HttpContext ctx) => ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    builder.Services.AddRateLimiter(o =>
    {
        o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        o.OnRejected = async (ctx, ct) =>
        {
            ctx.HttpContext.Response.ContentType = "application/problem+json";
            await ctx.HttpContext.Response.WriteAsync(JsonSerializer.Serialize(new ProblemDetails
            {
                Status = 429, Title = "Too many requests. Please wait a moment and try again."
            }), ct);
        };
        o.AddPolicy("login", ctx => RateLimitPartition.GetFixedWindowLimiter(ClientKey(ctx),
            _ => new FixedWindowRateLimiterOptions { PermitLimit = config.GetValue("RateLimits:LoginPerMinute", 10), Window = TimeSpan.FromMinutes(1) }));
        o.AddPolicy("passwordReset", ctx => RateLimitPartition.GetFixedWindowLimiter(ClientKey(ctx),
            _ => new FixedWindowRateLimiterOptions { PermitLimit = config.GetValue("RateLimits:PasswordResetPerMinute", 6), Window = TimeSpan.FromMinutes(1) }));
        o.AddPolicy("submission", ctx => RateLimitPartition.GetFixedWindowLimiter(ClientKey(ctx),
            _ => new FixedWindowRateLimiterOptions { PermitLimit = config.GetValue("RateLimits:SubmissionsPer10Minutes", 6), Window = TimeSpan.FromMinutes(10) }));
        o.AddPolicy("tracking", ctx => RateLimitPartition.GetFixedWindowLimiter(ClientKey(ctx),
            _ => new FixedWindowRateLimiterOptions { PermitLimit = 240, Window = TimeSpan.FromMinutes(1) }));
        o.AddPolicy("public", ctx => RateLimitPartition.GetFixedWindowLimiter(ClientKey(ctx),
            _ => new FixedWindowRateLimiterOptions { PermitLimit = config.GetValue("RateLimits:PublicPerMinute", 600), Window = TimeSpan.FromMinutes(1) }));
    });

    // ---- Reverse proxy support (Angular SSR server / IIS / Azure) ----
    builder.Services.Configure<ForwardedHeadersOptions>(o =>
    {
        o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
        o.ForwardLimit = config.GetValue("ForwardedHeaders:ForwardLimit", 2);
        foreach (var proxy in config.GetSection("ForwardedHeaders:KnownProxies").Get<string[]>() ?? [])
            if (IPAddress.TryParse(proxy, out var ip)) o.KnownProxies.Add(ip);
        // PaaS hosting (Azure App Service front ends, Netlify proxy) uses changing proxy addresses.
        // When enabled, the last ForwardLimit hops of X-Forwarded-* are trusted; the API must then
        // only be reachable through those proxies (App Service always is).
        if (config.GetValue("ForwardedHeaders:TrustAllProxies", false))
        {
            o.KnownIPNetworks.Clear();
            o.KnownProxies.Clear();
        }
    });

    builder.Services.AddControllers()
        .AddJsonOptions(o =>
        {
            o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
            o.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.Never;
        });
    builder.Services.AddProblemDetails();
    builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
    builder.Services.AddEndpointsApiExplorer();
    builder.Services.AddSwaggerGen(c => c.SwaggerDoc("v1", new() { Title = "IE Happy News API", Version = "v1" }));
    builder.Services.AddHsts(o => { o.MaxAge = TimeSpan.FromDays(365); o.IncludeSubDomains = true; });

    var app = builder.Build();

    // ---- Command line: provision a new customer website, then exit ----
    if (args.Length > 0 && args[0] == "provision-site")
    {
        await ProvisionSiteCommand(app, args);
        return 0;
    }

    // ---- Command line: print the CREATE script for the current model and Database:Schema, then exit ----
    if (args.Length > 0 && args[0] == "print-create-script")
    {
        using var scriptScope = app.Services.CreateScope();
        Console.WriteLine(scriptScope.ServiceProvider.GetRequiredService<AppDbContext>().Database.GenerateCreateScript());
        return 0;
    }

    // ---- Command line: create a BidAggregator administrator, then exit ----
    if (await BidAggregatorModule.RunBidAggregatorCommandAsync(app.Services, args) is { } output)
    {
        Console.WriteLine(output);
        return 0;
    }
    if (await TakeoffXpressModule.RunTakeoffXpressCommandAsync(app.Services, args) is { } takeoffOutput)
    {
        Console.WriteLine(takeoffOutput);
        return 0;
    }

    using (var scope = app.Services.CreateScope())
    {
        await scope.ServiceProvider.GetRequiredService<DbInitializer>().InitializeAsync();
    }
    await BidAggregatorModule.InitializeBidAggregatorAsync(app.Services, env, app.Logger);
    await TakeoffXpressModule.InitializeTakeoffXpressAsync(app.Services, env, app.Logger);

    app.UseForwardedHeaders();
    app.UseExceptionHandler();
    if (!env.IsDevelopment()) app.UseHsts();
    if (config.GetValue("Https:Redirect", !env.IsDevelopment())) app.UseHttpsRedirection();
    app.UseMiddleware<SecurityHeadersMiddleware>();
    app.UseSerilogRequestLogging(o => o.GetLevel = (ctx, _, ex) =>
        ex != null || ctx.Response.StatusCode >= 500 ? Serilog.Events.LogEventLevel.Error
        : ctx.Request.Path.StartsWithSegments("/api/track") ? Serilog.Events.LogEventLevel.Verbose
        // BidAggregator's answer and preference links carry a token in the address: keep them out of the log.
        : ctx.Request.Path.StartsWithSegments("/api/bid/r") || ctx.Request.Path.StartsWithSegments("/api/bid/u") ? Serilog.Events.LogEventLevel.Verbose
        : Serilog.Events.LogEventLevel.Information);

    if (env.IsDevelopment() || config.GetValue("Swagger:Enabled", false))
    {
        app.UseSwagger();
        app.UseSwaggerUI(c => c.DocumentTitle = "IE Happy News API");
    }

    app.UseMiddleware<TenantResolutionMiddleware>();
    app.UseRateLimiter();
    app.UseAuthentication();
    BidAggregatorModule.UseBidAggregator(app);
    TakeoffXpressModule.UseTakeoffXpress(app);
    app.UseAuthorization();
    app.MapControllers();

    await app.RunAsync();
    return 0;
}
catch (Exception ex) when (ex is not HostAbortedException)
{
    Log.Fatal(ex, "The application failed to start");
    return 1;
}
finally
{
    await Log.CloseAndFlushAsync();
}

static async Task ProvisionSiteCommand(WebApplication app, string[] args)
{
    var file = args.SkipWhile(a => a != "--config").Skip(1).FirstOrDefault()
               ?? throw new ArgumentException("Usage: provision-site --config new-site.json");
    var request = JsonSerializer.Deserialize<SiteProvisionRequest>(await File.ReadAllTextAsync(file), new JsonSerializerOptions(JsonSerializerDefaults.Web))
                  ?? throw new ArgumentException("The configuration file is empty.");
    using var scope = app.Services.CreateScope();
    var initializer = scope.ServiceProvider.GetRequiredService<DbInitializer>();
    await initializer.InitializeAsync();
    using var siteScope = app.Services.CreateScope();
    var siteId = await siteScope.ServiceProvider.GetRequiredService<SiteProvisioner>().ProvisionAsync(request);
    Log.Information("Website '{Name}' created with SiteId {SiteId}. Point DNS for {Domain} at this server, then open https://{Domain}/wire-room/setup to create its first administrator.",
        request.WebsiteName, siteId, request.PrimaryDomain);
}

public partial class Program;
