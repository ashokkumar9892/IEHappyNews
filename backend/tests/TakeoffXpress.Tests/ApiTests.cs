using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TakeoffXpress.Api.Data;
using TakeoffXpress.Api.Services;

namespace TakeoffXpress.Tests;

/// <summary>
/// The real IE Happy News API with TakeoffXpress in it, on a disposable SQL Server database that is recreated for every run. It refuses any
/// database whose name does not end in "_Tests". Override the server with TAKEOFF_TEST_CONNECTION.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string Password = "Integration-Test-Pass-42", WebhookPassword = "webhook-test-password", House = "Acme Electric Supply";
    private static readonly string Folder = Path.Combine(Path.GetTempPath(), "takeoffxpress-tests", Guid.NewGuid().ToString("N"));
    private readonly string connection = Environment.GetEnvironmentVariable("TAKEOFF_TEST_CONNECTION") ?? "Server=localhost;Database=TakeoffXpress_Tests;Trusted_Connection=True;TrustServerCertificate=True";

    public FakeMail Mail { get; } = new();
    public FakeCounter[] Counters { get; } = [new("Claude"), new("Gemini"), new("OpenAI")];
    public HttpClient Admin { get; private set; } = null!;
    public HttpClient Checker { get; private set; } = null!;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureTestServices(s =>
        {
            s.AddSingleton<ITakeoffMailSender>(Mail);
            foreach (var d in s.Where(d => d.ServiceType == typeof(IPlanCounter)).ToList()) s.Remove(d);
            foreach (var c in Counters) s.AddSingleton<IPlanCounter>(c);
        });
    }

    public async Task InitializeAsync()
    {
        var server = new SqlConnectionStringBuilder(connection);
        var name = server.InitialCatalog;
        if (!name.EndsWith("_Tests", StringComparison.Ordinal)) throw new InvalidOperationException($"Refusing to run tests against '{name}'.");
        server.InitialCatalog = "master";
        await using (var c = new SqlConnection(server.ConnectionString))
        {
            await c.OpenAsync();
            await using var cmd = c.CreateCommand();
            cmd.CommandText = $"IF DB_ID(N'{name}') IS NOT NULL BEGIN ALTER DATABASE [{name}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{name}]; END";
            await cmd.ExecuteNonQueryAsync();
        }
        foreach (var (k, v) in new Dictionary<string, string>
                 {
                     ["ConnectionStrings__DefaultConnection"] = connection, ["Database__ApplyMigrationsOnStartup"] = "true", ["Seed__DemoContent"] = "false", ["Https__Redirect"] = "false",
                     ["Analytics__HashSecret"] = "integration-test-hash-secret-value", ["RateLimits__LoginPerMinute"] = "1000", ["Storage__UploadsPath"] = Path.Combine(Folder, "media"),
                     ["DataProtection__KeysPath"] = Path.Combine(Folder, "keys"), ["BidAggregator__App__Secret"] = "", ["TakeoffXpress__App__PublicUrl"] = "http://localhost:3001",
                     ["TakeoffXpress__App__WebhookPassword"] = WebhookPassword, ["TakeoffXpress__Database__ApplyMigrationsOnStartup"] = "true", ["TakeoffXpress__Seed__DemoContent"] = "false",
                     ["TakeoffXpress__Worker__Enabled"] = "false", ["TakeoffXpress__Storage__PlansPath"] = Path.Combine(Folder, "plans")
                 }) Environment.SetEnvironmentVariable(k, v);
        await WithAsync<AccountSetup>(async a =>
        {
            await a.SetPasswordAsync("admin@tests.example", "Admin", UserRole.Admin, Password);
            await a.SetPasswordAsync("checker@tests.example", "Checker", UserRole.Checker, Password);
            await a.SetPasswordAsync("second@tests.example", "Second", UserRole.Checker, Password);
        });
        Admin = await SignInAsync("admin@tests.example");
        Checker = await SignInAsync("checker@tests.example");
        (await Admin.PostAsJsonAsync("/api/takeoff/supply-houses", new { name = House, email = "quotes@acme.example", senders = "@acme.example", feePercent = 2, checkerSharePercent = 50, isActive = true })).EnsureSuccessStatusCode();
    }

    Task IAsyncLifetime.DisposeAsync()
    {
        if (Directory.Exists(Folder)) Directory.Delete(Folder, true);
        return Task.CompletedTask;
    }

    public async Task WithAsync<T>(Func<T, Task> use) where T : notnull
    {
        using var scope = Services.CreateScope();
        await use(scope.ServiceProvider.GetRequiredService<T>());
    }

    public HttpClient Session(bool csrf = true)
    {
        var cookies = new CookieContainer();
        var client = CreateDefaultClient(new Uri("http://localhost"), csrf ? [new CsrfHandler(cookies), new CookieContainerHandler(cookies)] : [new CookieContainerHandler(cookies)]);
        client.GetAsync("/api/takeoff/auth/csrf").GetAwaiter().GetResult();
        return client;
    }

    public async Task<HttpClient> SignInAsync(string email)
    {
        var client = Session();
        (await client.PostAsJsonAsync("/api/takeoff/auth/login", new { email, password = Password })).EnsureSuccessStatusCode();
        await client.GetAsync("/api/takeoff/auth/csrf");
        return client;
    }

    private static int count;
    public static readonly byte[] Pdf = "%PDF-1.4\n%test"u8.ToArray();

    public async Task<HttpResponseMessage> MailInAsync(string subject, string from = "counter@acme.example", byte[]? file = null, string id = "", string? spf = "Pass (sender SPF authorized)",
        string body = "FYI\n\nFrom: Joe Sparks <joe@sparks.example>\nSent: Monday", string password = WebhookPassword)
    {
        var client = CreateDefaultClient(new Uri("http://localhost"));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes("postmark:" + password)));
        return await client.PostAsJsonAsync("/api/takeoff/webhooks/postmark", new Dictionary<string, object?>
        {
            ["FromFull"] = new Dictionary<string, string> { ["Email"] = from }, ["Subject"] = subject, ["TextBody"] = body, ["MessageID"] = id.Length > 0 ? id : Guid.NewGuid().ToString(),
            ["Headers"] = spf is null ? [] : new[] { new Dictionary<string, string> { ["Name"] = "Received-SPF", ["Value"] = spf } },
            ["Attachments"] = file is null ? [] : new[] { new Dictionary<string, string> { ["Name"] = "plans.pdf", ["Content"] = Convert.ToBase64String(file), ["ContentType"] = "application/pdf" } }
        }, new JsonSerializerOptions());
    }

    public async Task<JobStatus> StatusAsync(int id) => Enum.Parse<JobStatus>((await JobAsync(id)).GetProperty("status").GetString()!);
    public Task<JsonElement> JobAsync(int id, HttpClient? as_ = null) => (as_ ?? Admin).GetFromJsonAsync<JsonElement>($"/api/takeoff/jobs/{id}");
    public async Task<int> IdOfAsync(string project)
    {
        var id = 0;
        await WithAsync<TakeoffDbContext>(async db => id = await db.Jobs.Where(j => j.ProjectName == project).Select(j => j.Id).SingleAsync());
        return id;
    }
    public Task CountAsync() => WithAsync<PipelineService>(async p => { while (await p.CountNextAsync()) { } });
    public Task ListAsync() => WithAsync<PipelineService>(async p => { while (await p.ListNextAsync()) { } });

    /// <summary>The checker approves the count, and one program makes the lists.</summary>
    public async Task ApproveCountAsync(int id)
    {
        (await Checker.PostAsJsonAsync($"/api/takeoff/jobs/{id}/count/approve", new { acceptMissingCounts = false })).EnsureSuccessStatusCode();
        await ListAsync();
    }
    public Task SendAsync() => WithAsync<PipelineService>(async p => { await p.NotifyCheckersAsync(); await p.SendApprovedAsync(); });

    /// <summary>A job that arrived by email and has been counted. Kitchen receptacles are flagged; the rest agrees.</summary>
    public async Task<int> CountedJobAsync()
    {
        var name = $"Project {Interlocked.Increment(ref count)}";
        for (var i = 0; i < 3; i++) (Counters[i].Fail, Counters[i].FailLists, Counters[i].WrongLists, Counters[i].Lines) = (null, null, 0, [("Kitchen", "receptacle", i == 1 ? 5 : 4), ("Hall", "switch_1p", 2)]);
        (await MailInAsync("Fwd: " + name, file: Pdf)).EnsureSuccessStatusCode();
        await CountAsync();
        return await IdOfAsync(name);
    }

    public async Task<int> SentJobAsync()
    {
        var id = await CountedJobAsync();
        await AnswerFlagsAsync(id);
        await ApproveCountAsync(id);
        (await Checker.PostAsJsonAsync($"/api/takeoff/jobs/{id}/approve", new { acceptDifferences = false })).EnsureSuccessStatusCode();
        await SendAsync();
        return id;
    }

    public async Task AnswerFlagsAsync(int id, int quantity = 4)
    {
        foreach (var l in (await JobAsync(id)).GetProperty("lines").EnumerateArray().Where(l => l.GetProperty("needsAnswer").GetBoolean()))
            (await Checker.PutAsJsonAsync($"/api/takeoff/jobs/{id}/lines/{l.GetProperty("id")}", new { quantity })).EnsureSuccessStatusCode();
    }
}

public sealed class CsrfHandler(CookieContainer cookies) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        if (cookies.GetCookies(request.RequestUri!)["XSRF-TOKEN"]?.Value is { } token) request.Headers.TryAddWithoutValidation("X-XSRF-TOKEN", token);
        return base.SendAsync(request, ct);
    }
}

public sealed class FakeMail : ITakeoffMailSender
{
    public ConcurrentQueue<Mail> Sent { get; } = new();
    public ConcurrentDictionary<string, bool> Failing { get; } = new();
    public IEnumerable<Mail> About(int job) => Sent.Where(m => m.Subject.Contains($"(TX-{job})"));

    public Task SendAsync(Mail mail, CancellationToken ct)
    {
        if (Failing.ContainsKey(mail.To)) throw new InvalidOperationException("The mail server is down.");
        Sent.Enqueue(mail);
        return Task.CompletedTask;
    }
}

public sealed class FakeCounter(string name) : IPlanCounter
{
    public string Name => name;
    public string Model => "fake";
    public bool IsConfigured => true;
    public int Calls;
    public string? Fail { get; set; }
    public string? FailLists { get; set; }
    /// <summary>How many times the next lists come back a box short.</summary>
    public int WrongLists { get; set; }
    public int ListCalls;
    public (string Room, string Device, int Quantity)[] Lines { get; set; } = [];

    public Task<CountResult> CountAsync(IReadOnlyList<PlanDocument> plans, IReadOnlyList<Device> devices, CancellationToken ct)
    {
        Interlocked.Increment(ref Calls);
        if (Fail is not null) throw new CountException(Fail);
        return Task.FromResult(new CountResult(Lines.Select(l => new CountLine { Room = l.Room, DeviceCode = l.Device, Gang = Opening.IsBoxDevice(l.Device) ? 1 : 0, Quantity = l.Quantity }).ToList(), null));
    }

    public Task<MaterialResult> BuildListAsync(Job job, IReadOnlyList<Device> devices, IReadOnlyList<string> problems, CancellationToken ct)
    {
        Interlocked.Increment(ref ListCalls);
        if (FailLists is not null) throw new CountException(FailLists);
        var lists = DemoCounter.PlainLists(job, devices);
        if (WrongLists-- > 0) lists.Lines.First(l => l.Category == "box").Calculated--;
        return Task.FromResult(lists);
    }
}

public class ApiTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private static async Task<string> TitleAsync(HttpResponseMessage r) => (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("title").GetString()!;

    [Fact]
    public async Task A_forwarded_plan_goes_all_the_way_to_a_paid_order()
    {
        var id = await api.CountedJobAsync();
        var job = await api.JobAsync(id);
        Assert.Equal("Joe Sparks", job.GetProperty("contractorName").GetString());
        var flagged = Assert.Single(job.GetProperty("lines").EnumerateArray(), l => l.GetProperty("needsAnswer").GetBoolean());
        Assert.Equal((4, 5), (flagged.GetProperty("quantity").GetInt32(), flagged.GetProperty("counts").GetProperty("Gemini").GetInt32()));

        // Nothing goes out before the approval, and the approval needs every flag answered.
        await api.SendAsync();
        Assert.All(api.Mail.About(id), m => Assert.EndsWith("@tests.example", m.To));
        var early = await api.Checker.PostAsJsonAsync($"/api/takeoff/jobs/{id}/count/approve", new { acceptMissingCounts = true });
        Assert.Equal((HttpStatusCode.BadRequest, "1 flagged line still needs an answer."), (early.StatusCode, await TitleAsync(early)));
        await api.AnswerFlagsAsync(id, 5);
        Assert.Equal(HttpStatusCode.Conflict, (await api.Checker.PostAsJsonAsync($"/api/takeoff/jobs/{id}/approve", new { acceptDifferences = true })).StatusCode); // no lists yet
        await api.ApproveCountAsync(id);
        await api.SendAsync();
        Assert.All(api.Mail.About(id), m => Assert.EndsWith("@tests.example", m.To)); // approving the count sends nothing
        job = await api.JobAsync(id);
        Assert.Equal(("ListReview", 0), (job.GetProperty("status").GetString(), job.GetProperty("problems").GetArrayLength()));
        Assert.Equal(HttpStatusCode.NoContent, (await api.Checker.PostAsJsonAsync($"/api/takeoff/jobs/{id}/approve", new { acceptDifferences = false })).StatusCode);
        await api.SendAsync();
        await api.SendAsync();
        Assert.Single(api.Mail.About(id), m => m.To == "quotes@acme.example");
        var contractor = Assert.Single(api.Mail.About(id), m => m.To == "joe@sparks.example");
        Assert.Contains("ROUGH\n7 ea  1-gang box\n\nTRIM\n5 ea  Duplex receptacle", contractor.Text);

        // No fee until the contractor orders.
        Assert.Equal(JsonValueKind.Null, (await api.JobAsync(id)).GetProperty("fee").ValueKind);
        (await api.Admin.PutAsJsonAsync($"/api/takeoff/jobs/{id}/order", new { amount = 10000 })).EnsureSuccessStatusCode();
        job = await api.JobAsync(id);
        Assert.Equal((200m, 100m, 100m), (job.GetProperty("fee").GetDecimal(), job.GetProperty("checkerFee").GetDecimal(), job.GetProperty("companyFee").GetDecimal()));
        (await api.Admin.PutAsJsonAsync($"/api/takeoff/jobs/{id}/checker-paid", new { done = true })).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Conflict, (await api.Admin.PutAsJsonAsync($"/api/takeoff/jobs/{id}/order", new { amount = 9000 })).StatusCode);
    }

    [Fact]
    public async Task The_same_email_delivered_twice_makes_one_job()
    {
        for (var i = 0; i < 2; i++) (await api.MailInAsync("Twice", file: ApiFactory.Pdf, id: "same-id")).EnsureSuccessStatusCode();
        Assert.True(await api.IdOfAsync("Twice") > 0);
    }

    [Theory]
    [InlineData("Stranger", "someone@else.example", true, "Pass"), InlineData("Spoofed", "counter@acme.example", true, "Fail (not authorized)"), InlineData("Unchecked", "counter@acme.example", true, null)]
    [InlineData("No plans", "counter@acme.example", false, "Pass")]
    public async Task Doubtful_emails_wait_for_a_person_and_cost_nothing(string subject, string from, bool plans, string? spf)
    {
        (await api.MailInAsync(subject, from, plans ? ApiFactory.Pdf : null, spf: spf)).EnsureSuccessStatusCode();
        var before = api.Counters[0].Calls;
        await api.CountAsync();
        var id = await api.IdOfAsync(subject);
        Assert.Equal((JobStatus.Held, before), (await api.StatusAsync(id), api.Counters[0].Calls));
        if (plans && from.EndsWith("@acme.example"))
        {
            (await api.Checker.PostAsync($"/api/takeoff/jobs/{id}/release", null)).EnsureSuccessStatusCode();
            await api.CountAsync();
            Assert.Equal(JobStatus.Review, await api.StatusAsync(id));
        }
        else Assert.Equal(HttpStatusCode.BadRequest, (await api.Checker.PostAsync($"/api/takeoff/jobs/{id}/release", null)).StatusCode);
    }

    [Fact]
    public async Task The_webhook_needs_its_password() =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.MailInAsync("Wrong password", file: ApiFactory.Pdf, password: "guess")).StatusCode);

    [Fact]
    public async Task A_failed_program_is_shown_can_be_retried_and_blocks_approval_until_accepted()
    {
        var id = await api.CountedJobAsync(); // resets the counters
        for (var i = 0; i < 3; i++) api.Counters[i].Lines = [("Den", "receptacle", 3)];
        api.Counters[1].Fail = "Out of credit";
        (await api.MailInAsync("One fails", file: ApiFactory.Pdf)).EnsureSuccessStatusCode();
        await api.CountAsync();
        id = await api.IdOfAsync("One fails");
        Assert.Contains("Out of credit", (await api.JobAsync(id)).GetProperty("runs").GetRawText());
        Assert.Contains("Fewer than three", await TitleAsync(await api.Checker.PostAsJsonAsync($"/api/takeoff/jobs/{id}/count/approve", new { acceptMissingCounts = false })));

        var calls = api.Counters.Select(c => c.Calls).ToArray();
        (api.Counters[1].Fail, api.Counters[1].Lines) = (null, [("Den", "receptacle", 4)]);
        (await api.Checker.PostAsync($"/api/takeoff/jobs/{id}/retry", null)).EnsureSuccessStatusCode();
        await api.CountAsync();
        Assert.Equal([calls[0], calls[1] + 1, calls[2]], api.Counters.Select(c => c.Calls)); // finished counts are not paid for again
        Assert.True((await api.JobAsync(id)).GetProperty("lines")[0].GetProperty("needsAnswer").GetBoolean());
    }

    [Fact]
    public async Task Rooms_with_two_names_can_be_joined()
    {
        await api.CountedJobAsync();
        for (var i = 0; i < 3; i++) api.Counters[i].Lines = [(i == 0 ? "Family Room" : "Great Room", "receptacle", 6)];
        (await api.MailInAsync("Two names", file: ApiFactory.Pdf)).EnsureSuccessStatusCode();
        await api.CountAsync();
        var id = await api.IdOfAsync("Two names");
        Assert.Equal(2, (await api.JobAsync(id)).GetProperty("lines").GetArrayLength());
        (await api.Checker.PostAsJsonAsync($"/api/takeoff/jobs/{id}/rooms/rename", new { from = "Family Room", to = "Great Room" })).EnsureSuccessStatusCode();
        var line = Assert.Single((await api.JobAsync(id)).GetProperty("lines").EnumerateArray());
        Assert.Equal((6, JsonValueKind.Null), (line.GetProperty("quantity").GetInt32(), line.GetProperty("flag").ValueKind));
    }

    [Fact]
    public async Task A_list_that_fails_to_send_is_tried_again_and_the_one_that_went_out_is_not_repeated()
    {
        var id = await api.CountedJobAsync();
        await api.AnswerFlagsAsync(id);
        await api.Checker.PutAsJsonAsync($"/api/takeoff/jobs/{id}", new { supplyHouseId = (await api.JobAsync(id)).GetProperty("supplyHouseId").GetInt32(), projectName = "Bounces", contractorEmail = "down@sparks.example" });
        api.Mail.Failing["down@sparks.example"] = true;
        await api.ApproveCountAsync(id);
        (await api.Checker.PostAsJsonAsync($"/api/takeoff/jobs/{id}/approve", new { acceptDifferences = false })).EnsureSuccessStatusCode();
        await api.SendAsync();
        Assert.Equal(JobStatus.Approved, await api.StatusAsync(id));
        Assert.Contains("mail server is down", (await api.JobAsync(id)).GetProperty("sendError").GetString());
        api.Mail.Failing.Clear();
        await api.WithAsync<TakeoffDbContext>(db => db.Jobs.Where(j => j.Id == id).ExecuteUpdateAsync(s => s.SetProperty(j => j.NextSendAt, DateTime.UtcNow.AddMinutes(-1))));
        await api.SendAsync();
        Assert.Equal(JobStatus.Sent, await api.StatusAsync(id));
        Assert.Single(api.Mail.About(id), m => m.To == "quotes@acme.example");
        Assert.Single(api.Mail.About(id), m => m.To == "down@sparks.example");
    }

    [Fact]
    public async Task A_sent_list_is_locked_until_reopened_and_goes_out_again_as_revised()
    {
        var id = await api.SentJobAsync();
        var line = (await api.JobAsync(id)).GetProperty("lines")[0].GetProperty("id").GetInt32();
        Assert.Equal(HttpStatusCode.Conflict, (await api.Checker.PutAsJsonAsync($"/api/takeoff/jobs/{id}/lines/{line}", new { quantity = 9 })).StatusCode);
        (await api.Checker.PostAsync($"/api/takeoff/jobs/{id}/reopen", null)).EnsureSuccessStatusCode();
        (await api.Checker.PostAsync($"/api/takeoff/jobs/{id}/count/reopen", null)).EnsureSuccessStatusCode();
        (await api.Checker.PutAsJsonAsync($"/api/takeoff/jobs/{id}/lines/{line}", new { quantity = 9 })).EnsureSuccessStatusCode();
        await api.SendAsync();
        Assert.Single(api.Mail.About(id), m => m.To == "quotes@acme.example");
        await api.ApproveCountAsync(id);
        (await api.Checker.PostAsJsonAsync($"/api/takeoff/jobs/{id}/approve", new { acceptDifferences = false })).EnsureSuccessStatusCode();
        await api.SendAsync();
        Assert.Single(api.Mail.About(id), m => m.To == "quotes@acme.example" && m.Subject.StartsWith("REVISED"));
    }

    [Fact]
    public async Task Each_kind_of_account_reaches_only_its_own_things()
    {
        var id = await api.SentJobAsync();
        (await api.Admin.PutAsJsonAsync($"/api/takeoff/jobs/{id}/order", new { amount = 7777 })).EnsureSuccessStatusCode();
        var other = await api.SignInAsync("second@tests.example");
        var mine = await api.JobAsync(id, api.Checker);
        Assert.Equal(77.77m, mine.GetProperty("checkerFee").GetDecimal());
        foreach (var (who, text) in new[] { ("checker", mine.GetRawText()), ("other", (await api.JobAsync(id, other)).GetRawText()), ("list", await api.Checker.GetStringAsync("/api/takeoff/jobs")) })
            Assert.False(text.Contains("7777") || text.Contains("7,777") || text.Contains("155.54"), $"{who} can see the order amount or the whole fee");
        Assert.Equal(JsonValueKind.Null, (await api.JobAsync(id, other)).GetProperty("checkerFee").ValueKind);

        foreach (var path in new[] { "accounts", "setup" }) Assert.Equal(HttpStatusCode.Forbidden, (await api.Checker.GetAsync($"/api/takeoff/{path}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await api.Checker.PutAsJsonAsync($"/api/takeoff/jobs/{id}/order", new { amount = 1 })).StatusCode);
        var open = await api.CountedJobAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await api.Admin.PostAsJsonAsync($"/api/takeoff/jobs/{open}/count/approve", new { acceptMissingCounts = true })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await api.Admin.PostAsJsonAsync($"/api/takeoff/jobs/{open}/approve", new { acceptDifferences = true })).StatusCode);
        foreach (var path in new[] { "jobs", $"jobs/{id}", "catalog", "supply-houses", $"jobs/{id}/lists/contractor", $"jobs/{id}/files/1" })
            Assert.Equal(HttpStatusCode.Unauthorized, (await api.Session().GetAsync($"/api/takeoff/{path}")).StatusCode);
    }

    [Fact]
    public async Task Changes_need_the_csrf_header()
    {
        var r = await api.Session(csrf: false).PostAsJsonAsync("/api/takeoff/auth/login", new { email = "admin@tests.example", password = ApiFactory.Password });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }

    [Fact]
    public async Task Plans_can_be_uploaded_and_read_back_but_only_pdfs()
    {
        var house = 0;
        await api.WithAsync<TakeoffDbContext>(async db => house = (await db.SupplyHouses.SingleAsync(h => h.Name == ApiFactory.House)).Id);
        async Task<HttpResponseMessage> Upload(byte[] content) => await api.Checker.PostAsync("/api/takeoff/jobs", new MultipartFormDataContent
            { { new StringContent(house.ToString()), "supplyHouseId" }, { new StringContent("Uploaded"), "projectName" }, { new ByteArrayContent(content), "files", "../../plans.pdf" } });
        Assert.Contains("not a PDF", await TitleAsync(await Upload("MZ"u8.ToArray())));
        var id = (await (await Upload(ApiFactory.Pdf)).EnsureSuccessStatusCode().Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        var file = (await api.JobAsync(id)).GetProperty("files")[0];
        Assert.Equal("plans.pdf", file.GetProperty("name").GetString());
        Assert.Equal(ApiFactory.Pdf, await api.Checker.GetByteArrayAsync($"/api/takeoff/jobs/{id}/files/{file.GetProperty("id")}"));
        await api.CountAsync();
    }

    [Fact]
    public async Task People_can_change_their_own_password_which_ends_their_other_sign_ins()
    {
        const string email = "changer@tests.example", chosen = "Chosen-by-me-2026";
        await api.WithAsync<AccountSetup>(a => a.SetPasswordAsync(email, "Changer", UserRole.Checker, ApiFactory.Password));
        var (here, elsewhere) = (await api.SignInAsync(email), await api.SignInAsync(email));
        Task<HttpResponseMessage> Change(HttpClient c, string currentPassword, string newPassword) => c.PostAsJsonAsync("/api/takeoff/auth/password", new { currentPassword, newPassword });
        Task<HttpResponseMessage> SignIn(string password) => api.Session().PostAsJsonAsync("/api/takeoff/auth/login", new { email, password });

        Assert.Equal(HttpStatusCode.Unauthorized, (await Change(api.Session(), ApiFactory.Password, chosen)).StatusCode);
        Assert.Contains("current password", await TitleAsync(await Change(here, "Wrong-Password-1", chosen)));
        Assert.Contains("uppercase", await TitleAsync(await Change(here, ApiFactory.Password, "takeoffxpress01#2026")));
        Assert.Equal(HttpStatusCode.NoContent, (await SignIn(ApiFactory.Password)).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await Change(here, ApiFactory.Password, chosen)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await here.GetAsync("/api/takeoff/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await elsewhere.GetAsync("/api/takeoff/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SignIn(ApiFactory.Password)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await SignIn(chosen)).StatusCode);
    }

    [Fact]
    public async Task Big_plans_can_be_sent_in_pieces()
    {
        var house = 0;
        await api.WithAsync<TakeoffDbContext>(async db => house = (await db.SupplyHouses.SingleAsync(h => h.Name == ApiFactory.House)).Id);
        var plan = ApiFactory.Pdf.Concat(Enumerable.Range(0, 9_000_000).Select(i => (byte)i)).ToArray();
        var upload = Guid.NewGuid();
        Task<HttpResponseMessage> Piece(HttpClient who, int offset, int length) => who.PostAsync($"/api/takeoff/jobs/uploads/{upload}?offset={offset}", new ByteArrayContent(plan, offset, length));
        Task<HttpResponseMessage> Create(HttpClient who) => who.PostAsync("/api/takeoff/jobs", new MultipartFormDataContent
            { { new StringContent(house.ToString()), "supplyHouseId" }, { new StringContent("Big"), "projectName" }, { new StringContent(upload.ToString()), "uploads" }, { new StringContent("big plans.pdf"), "uploadNames" } });

        (await Piece(api.Checker, 0, 4_000_000)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Conflict, (await Piece(api.Checker, 8_000_000, 1000)).StatusCode); // a gap
        (await Piece(api.Checker, 4_000_000, 4_000_000)).EnsureSuccessStatusCode();
        (await Piece(api.Checker, 4_000_000, 4_000_000)).EnsureSuccessStatusCode(); // sent again after a lost answer
        (await Piece(api.Checker, 8_000_000, plan.Length - 8_000_000)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, (await Piece(api.Session(), 0, 10)).StatusCode);
        Assert.Contains("incomplete", await TitleAsync(await Create(api.Admin))); // someone else's upload

        var id = (await (await Create(api.Checker)).EnsureSuccessStatusCode().Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        var file = (await api.JobAsync(id)).GetProperty("files")[0];
        Assert.Equal("big plans.pdf", file.GetProperty("name").GetString());
        Assert.Equal(plan, await api.Checker.GetByteArrayAsync($"/api/takeoff/jobs/{id}/files/{file.GetProperty("id")}"));
        await api.CountAsync();
    }

    [Fact]
    public async Task Lists_that_do_not_add_up_are_tried_once_more_and_then_need_a_persons_yes()
    {
        var id = await api.CountedJobAsync();
        await api.AnswerFlagsAsync(id);
        var claude = api.Counters[0];
        (claude.WrongLists, var before) = (1, claude.ListCalls);
        await api.ApproveCountAsync(id);
        var job = await api.JobAsync(id);
        Assert.Equal((before + 2, 0), (claude.ListCalls, job.GetProperty("problems").GetArrayLength()));

        claude.WrongLists = 2;
        (await api.Checker.PostAsync($"/api/takeoff/jobs/{id}/lists/rebuild", null)).EnsureSuccessStatusCode();
        await api.ListAsync();
        job = await api.JobAsync(id);
        Assert.Contains("1-gang boxes on the rough list: the count has 6, the list has 5", job.GetProperty("problems").GetRawText());
        Assert.Contains("do not match", await TitleAsync(await api.Checker.PostAsJsonAsync($"/api/takeoff/jobs/{id}/approve", new { acceptDifferences = false })));
        var box = job.GetProperty("materials").EnumerateArray().Single(m => m.GetProperty("description").GetString() == "1-gang box").GetProperty("id").GetInt32();
        (await api.Checker.PutAsJsonAsync($"/api/takeoff/jobs/{id}/materials/{box}", new { quantity = 6 })).EnsureSuccessStatusCode();
        (await api.Checker.PostAsJsonAsync($"/api/takeoff/jobs/{id}/materials", new { list = "Trim", description = "Touch-up paint", unit = "can", quantity = 1 })).EnsureSuccessStatusCode();
        Assert.Equal(0, (await api.JobAsync(id)).GetProperty("problems").GetArrayLength());
        foreach (var which in new[] { "count", "contractor", "supply-house" }) Assert.Equal(HttpStatusCode.OK, (await api.Checker.GetAsync($"/api/takeoff/jobs/{id}/lists/{which}")).StatusCode);
        (await api.Checker.PostAsJsonAsync($"/api/takeoff/jobs/{id}/approve", new { acceptDifferences = false })).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task The_next_program_makes_the_lists_when_one_fails_and_a_total_failure_can_be_tried_again()
    {
        var id = await api.CountedJobAsync();
        await api.AnswerFlagsAsync(id);
        api.Counters[0].FailLists = "Out of credit";
        await api.ApproveCountAsync(id);
        Assert.StartsWith("Gemini", (await api.JobAsync(id)).GetProperty("listModel").GetString());
        await api.CountedJobAsync();
        id = await api.CountedJobAsync();
        await api.AnswerFlagsAsync(id);
        foreach (var counter in api.Counters) counter.FailLists = "Out of credit";
        await api.ApproveCountAsync(id);
        Assert.Contains("Out of credit", (await api.JobAsync(id)).GetProperty("listError").GetString());
        Assert.Contains("empty", await TitleAsync(await api.Checker.PostAsJsonAsync($"/api/takeoff/jobs/{id}/approve", new { acceptDifferences = true })));
        foreach (var counter in api.Counters) counter.FailLists = null;
        (await api.Checker.PostAsync($"/api/takeoff/jobs/{id}/lists/rebuild", null)).EnsureSuccessStatusCode();
        await api.ListAsync();
        Assert.Equal(JsonValueKind.Null, (await api.JobAsync(id)).GetProperty("listError").ValueKind);
    }

    [Fact]
    public async Task A_checker_can_add_a_box_with_mixed_devices_and_fill_in_job_details()
    {
        var id = await api.CountedJobAsync();
        Task<HttpResponseMessage> Add(int gang) => api.Checker.PostAsJsonAsync($"/api/takeoff/jobs/{id}/lines", new { room = "Den", gang, contents = new[] { new { device = "switch_1p", number = 2 }, new { device = "receptacle", number = 2 } }, quantity = 3 });
        Assert.Contains("do not fit", await TitleAsync(await Add(3)));
        (await Add(4)).EnsureSuccessStatusCode();
        Assert.Contains("already has this", await TitleAsync(await Add(4)));
        var house = (await api.JobAsync(id)).GetProperty("supplyHouseId").GetInt32();
        (await api.Checker.PutAsJsonAsync($"/api/takeoff/jobs/{id}", new { supplyHouseId = house, projectName = "Detailed", roughDate = "2027-02-01", squareFootage = 2400, fixturesBy = "Owner" })).EnsureSuccessStatusCode();
        var job = await api.JobAsync(id);
        Assert.Equal(("2027-02-01", 2400), (job.GetProperty("roughDate").GetString(), job.GetProperty("squareFootage").GetInt32()));
        var den = job.GetProperty("lines").EnumerateArray().Single(l => l.GetProperty("room").GetString() == "Den");
        Assert.Equal((4, 2), (den.GetProperty("gang").GetInt32(), den.GetProperty("items").GetArrayLength()));
    }

    [Fact]
    public async Task A_switched_off_account_is_out_at_once()
    {
        await api.WithAsync<AccountSetup>(a => a.SetPasswordAsync("leaver@tests.example", "Leaver", UserRole.Checker, ApiFactory.Password));
        var leaver = await api.SignInAsync("leaver@tests.example");
        await api.WithAsync<TakeoffDbContext>(db => db.Users.Where(u => u.Email == "leaver@tests.example").ExecuteUpdateAsync(s => s.SetProperty(u => u.IsActive, false)));
        Assert.Equal(HttpStatusCode.Unauthorized, (await leaver.GetAsync("/api/takeoff/auth/me")).StatusCode);
    }

    [Fact]
    public Task The_database_refuses_a_sent_job_without_an_approval() => api.WithAsync<TakeoffDbContext>(async db =>
    {
        db.Jobs.Add(new Job { ProjectName = "Never approved", Status = JobStatus.Sent });
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    });

    [Fact]
    public Task Our_tables_are_all_in_our_own_schema() => api.WithAsync<TakeoffDbContext>(async db =>
    {
        Assert.All(db.Model.GetEntityTypes(), e => Assert.Equal(TakeoffDbContext.Schema, e.GetSchema()));
        Assert.Equal(0, await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS [Value] FROM sys.tables t JOIN sys.tables o ON o.name = t.name AND o.schema_id <> t.schema_id WHERE t.schema_id = SCHEMA_ID('takeoff') AND o.schema_id NOT IN (SCHEMA_ID('dbo'))").SingleAsync());
        Assert.Equal(HttpStatusCode.OK, (await api.CreateDefaultClient(new Uri("http://localhost")).GetAsync("/api/health")).StatusCode);
    });
}
