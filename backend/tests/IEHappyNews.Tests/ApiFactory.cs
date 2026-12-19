using IEHappyNews.Core.Entities;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Collections.Concurrent;
using IEHappyNews.Infrastructure.Provisioning;
using IEHappyNews.Infrastructure.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.AspNetCore.TestHost;
using IEHappyNews.Infrastructure.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace IEHappyNews.Tests;

/// <summary>
/// Hosts the real API against a dedicated, disposable SQL Server database (IEHappyNews_Tests by default,
/// override with IEHN_TEST_CONNECTION). The database is dropped and recreated for every test run.
/// It refuses to run against any database whose name does not end in "_Tests".
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string SetupToken = "integration-test-setup-token";
    public const string AdminEmail = "admin@tests.local";
    public const string AdminPassword = "Integration-Test-Pass-42";
    public const string SecondHost = "second.test";
    public const string UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/140.0 Safari/537.36";

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    /// <summary>Captures outgoing email instead of sending it.</summary>
    public FakeEmailSender Mail { get; } = new();

    private readonly string connectionString = Environment.GetEnvironmentVariable("IEHN_TEST_CONNECTION")
        ?? "Server=localhost;Database=IEHappyNews_Tests;Trusted_Connection=True;TrustServerCertificate=True";

    /// <summary>
    /// Program.cs reads configuration while the builder is created, before WebApplicationFactory overrides apply,
    /// so test settings are supplied as environment variables (read by WebApplication.CreateBuilder).
    /// </summary>
    private Dictionary<string, string> TestSettings() => new()
    {
        ["ConnectionStrings__DefaultConnection"] = connectionString,
        ["Setup__Token"] = SetupToken,
        ["Seed__DemoContent"] = "true",
        ["Seed__ExtraDomains__0"] = "localhost",
        ["Seed__ExtraDomains__1"] = "127.0.0.1",
        ["Analytics__HashSecret"] = "integration-test-hash-secret-value",
        ["Https__Redirect"] = "false",
        ["RateLimits__LoginPerMinute"] = "100",
        ["RateLimits__PasswordResetPerMinute"] = "100",
        ["RateLimits__SubmissionsPer10Minutes"] = "100",
        ["Storage__UploadsPath"] = Path.Combine(Path.GetTempPath(), "iehn-tests-media")
    };

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        foreach (var (k, v) in TestSettings()) builder.UseSetting(k.Replace("__", ":"), v);
        builder.ConfigureTestServices(s => s.AddSingleton<IEmailSender>(Mail));
    }

    public async Task InitializeAsync()
    {
        var csb = new SqlConnectionStringBuilder(connectionString);
        var dbName = csb.InitialCatalog;
        if (!dbName.EndsWith("_Tests", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"Refusing to run integration tests against '{dbName}'. Use a database whose name ends in _Tests.");
        csb.InitialCatalog = "master";
        await using (var conn = new SqlConnection(csb.ConnectionString))
        {
            await conn.OpenAsync();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = $"IF DB_ID(N'{dbName}') IS NOT NULL BEGIN ALTER DATABASE [{dbName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{dbName}]; END";
            await cmd.ExecuteNonQueryAsync();
        }

        foreach (var (k, v) in TestSettings()) Environment.SetEnvironmentVariable(k, v);
        _ = Services; // starts the host: migrations + IE Happy News site + demo content

        // Defence in depth: never write test data anywhere but the disposable test database.
        using (var scope = Services.CreateScope())
        {
            var used = scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.GetDbConnection().Database;
            if (!string.Equals(used, dbName, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"The API is connected to '{used}', not the test database '{dbName}'. Aborting before any test writes.");
        }

        // A second, independent newspaper to prove tenant isolation.
        using (var scope = Services.CreateScope())
        {
            var provisioner = scope.ServiceProvider.GetRequiredService<SiteProvisioner>();
            await provisioner.ProvisionAsync(new SiteProvisionRequest
            {
                SiteKey = "second", WebsiteName = "Second Town Gazette", PrimaryDomain = SecondHost, GeographicArea = "Second County",
                State = "California", Subtitle = "Test", ContactEmail = "editor@second.test",
                Counties = [new CountyDefinition { Name = "Second County", Cities = ["Alpha", "Beta"] }]
            });
        }

        var client = CreateSession();
        var setup = await client.PostAsJsonAsync("/api/auth/setup", new { setupToken = SetupToken, email = AdminEmail, password = AdminPassword, displayName = "Test Admin" });
        if (!setup.IsSuccessStatusCode) throw new InvalidOperationException("Setup failed: " + await setup.Content.ReadAsStringAsync());
    }

    Task IAsyncLifetime.DisposeAsync() => Task.CompletedTask;

    /// <summary>An HTTP client with its own cookie jar that sends the CSRF header automatically.</summary>
    public HttpClient CreateSession(string host = "localhost")
    {
        var cookies = new CookieContainer();
        var client = CreateDefaultClient(new Uri($"http://{host}"), new CsrfHandler(cookies), new CookieContainerHandler(cookies));
        client.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
        client.GetAsync("/api/auth/csrf").GetAwaiter().GetResult();
        return client;
    }

    /// <summary>The names on disk of a submission's private files.</summary>
    public List<string> StoredNamesFor(int submissionId)
    {
        using var scope = Services.CreateScope();
        var purpose = MediaFile.SubmissionPurpose(submissionId);
        var names = scope.ServiceProvider.GetRequiredService<AppDbContext>().MediaFiles.IgnoreQueryFilters()
            .Where(m => m.Purpose == purpose).Select(m => m.StoredFileName).ToList();
        return names.Count > 0 ? names : throw new InvalidOperationException("No files were stored.");
    }

    private HttpClient? adminSession;

    /// <summary>One signed-in administrator session shared by the tests (signing in repeatedly would trip the login rate limit).</summary>
    public async Task<HttpClient> AdminAsync()
    {
        if (adminSession is not null) return adminSession;
        var client = CreateSession();
        var r = await client.PostAsJsonAsync("/api/auth/login", new { email = AdminEmail, password = AdminPassword, rememberMe = false });
        r.EnsureSuccessStatusCode();
        await client.GetAsync("/api/auth/csrf"); // the antiforgery token is bound to the signed-in user
        return adminSession = client;
    }

    private sealed class CsrfHandler(CookieContainer cookies) : DelegatingHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var token = cookies.GetCookies(request.RequestUri!)["XSRF-TOKEN"]?.Value;
            if (token is not null) request.Headers.TryAddWithoutValidation("X-XSRF-TOKEN", token);
            return base.SendAsync(request, ct);
        }
    }
}

public sealed class FakeEmailSender : IEmailSender
{
    public sealed record Mail(string To, string Subject, string Body);
    private readonly ConcurrentQueue<Mail> sent = new();

    public bool IsConfigured { get; set; } = true;
    /// <summary>Simulates a mail server that is down.</summary>
    public bool Fail { get; set; }

    public Task SendAsync(string toAddress, string fromName, string subject, string body, CancellationToken ct)
    {
        if (Fail) throw new InvalidOperationException("mail server is down");
        sent.Enqueue(new(toAddress, subject, body));
        return Task.CompletedTask;
    }

    /// <summary>Email is sent in the background, so wait briefly for it to arrive.</summary>
    public async Task<Mail?> WaitAsync(Func<Mail, bool> match, int milliseconds = 5000)
    {
        for (var waited = 0; ; waited += 50)
        {
            if (sent.FirstOrDefault(match) is { } m) return m;
            if (waited >= milliseconds) return null;
            await Task.Delay(50);
        }
    }
}

[CollectionDefinition("api")]
public class ApiCollection : ICollectionFixture<ApiFactory>;

public static class HttpExtensions
{
    public static async Task<JsonElement> JsonAsync(this HttpResponseMessage r)
    {
        var text = await r.Content.ReadAsStringAsync();
        return JsonDocument.Parse(text).RootElement.Clone();
    }
}
