using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace IEHappyNews.Tests;

[Collection("api")]
public class AuthTests(ApiFactory f)
{
    [Fact]
    public async Task Anonymous_visitors_cannot_use_admin_api()
    {
        var c = f.CreateSession();
        var r = await c.GetAsync("/api/admin/dashboard");
        Assert.Equal(HttpStatusCode.Unauthorized, r.StatusCode);
    }

    [Fact]
    public async Task Wrong_password_fails_with_a_generic_message()
    {
        var c = f.CreateSession();
        var r = await c.PostAsJsonAsync("/api/auth/login", new { email = ApiFactory.AdminEmail, password = "Not-The-Password-1", rememberMe = false });
        Assert.False(r.IsSuccessStatusCode);
        var unknown = await c.PostAsJsonAsync("/api/auth/login", new { email = "nobody@tests.local", password = "Not-The-Password-1", rememberMe = false });
        Assert.Equal(r.StatusCode, unknown.StatusCode);
        Assert.Equal((await r.JsonAsync()).GetProperty("title").GetString(), (await unknown.JsonAsync()).GetProperty("title").GetString());
    }

    [Fact]
    public async Task Setup_cannot_be_repeated_once_an_admin_exists()
    {
        var c = f.CreateSession();
        var r = await c.PostAsJsonAsync("/api/auth/setup", new { setupToken = ApiFactory.SetupToken, email = "intruder@tests.local", password = "Intruder-Password-1", displayName = "X" });
        Assert.False(r.IsSuccessStatusCode);
    }

    [Fact]
    public async Task State_changing_requests_require_the_csrf_header()
    {
        var admin = await f.AdminAsync();
        var req = new HttpRequestMessage(HttpMethod.Post, "/api/admin/stories/check-url") { Content = JsonContent.Create(new { url = "https://example.org/x" }) };
        // Bypass the CSRF handler by sending through a fresh client that shares no cookies: unauthenticated and no token.
        var raw = f.CreateClient();
        var r = await raw.SendAsync(req);
        Assert.True(r.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized);
        var ok = await admin.PostAsJsonAsync("/api/admin/stories/check-url", new { url = "https://example.org/x" });
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
    }
}

[Collection("api")]
public class StoryTests(ApiFactory f)
{
    private static object NewStory(string url, string headline, string action = "PublishNow", bool confirm = false) => new
    {
        headline, originalArticleUrl = url, newsSource = "Test Gazette", shortDescription = "A test story.", headlineType = "Standard",
        fontSize = "Medium", isFeatured = false, publishAction = action, scheduledDate = action == "Schedule" ? DateTime.UtcNow.AddDays(2) : (DateTime?)null,
        addToHomepage = true, confirmDuplicate = confirm, showContributorName = false
    };

    [Fact]
    public async Task Create_publish_archive_restore_and_delete()
    {
        var c = await f.AdminAsync();
        var url = $"https://example.org/news/{Guid.NewGuid():N}";
        var r = await c.PostAsJsonAsync("/api/admin/stories", NewStory(url, "Integration Story Lifecycle"));
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        var story = await r.JsonAsync();
        var id = story.GetProperty("storyId").GetInt32();
        Assert.Equal("Published", story.GetProperty("status").GetString());

        var feed = await (await c.GetAsync("/api/public/feed")).Content.ReadAsStringAsync();
        Assert.Contains("Integration Story Lifecycle", feed);

        var archived = await (await c.PostAsync($"/api/admin/stories/{id}/archive", null)).JsonAsync();
        Assert.Equal("Archived", archived.GetProperty("status").GetString());
        Assert.DoesNotContain("Integration Story Lifecycle", await (await c.GetAsync("/api/public/feed")).Content.ReadAsStringAsync());
        Assert.Contains("Integration Story Lifecycle", await (await c.GetAsync("/api/public/back-issues?q=Lifecycle")).Content.ReadAsStringAsync());

        var restored = await (await c.PostAsync($"/api/admin/stories/{id}/restore", null)).JsonAsync();
        Assert.Equal("Published", restored.GetProperty("status").GetString());

        Assert.True((await c.DeleteAsync($"/api/admin/stories/{id}")).IsSuccessStatusCode);
        Assert.DoesNotContain("Integration Story Lifecycle", await (await c.GetAsync("/api/public/feed")).Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Duplicate_urls_are_blocked_even_with_tracking_parameters()
    {
        var c = await f.AdminAsync();
        var slug = Guid.NewGuid().ToString("N");
        Assert.True((await c.PostAsJsonAsync("/api/admin/stories", NewStory($"https://example.org/dup/{slug}", "Original"))).IsSuccessStatusCode);

        var dup = await c.PostAsJsonAsync("/api/admin/stories", NewStory($"http://www.example.org/dup/{slug}/?utm_source=facebook", "Copy"));
        Assert.Equal(HttpStatusCode.Conflict, dup.StatusCode);
        var body = await dup.Content.ReadAsStringAsync();
        Assert.Contains("This article has already been published on", body);

        // Confirming does not override a live duplicate.
        var forced = await c.PostAsJsonAsync("/api/admin/stories", NewStory($"https://example.org/dup/{slug}", "Copy", confirm: true));
        Assert.Equal(HttpStatusCode.Conflict, forced.StatusCode);
    }

    [Fact]
    public async Task Previously_deleted_url_needs_confirmation()
    {
        var c = await f.AdminAsync();
        var url = $"https://example.org/redo/{Guid.NewGuid():N}";
        var first = await (await c.PostAsJsonAsync("/api/admin/stories", NewStory(url, "Once"))).JsonAsync();
        await c.DeleteAsync($"/api/admin/stories/{first.GetProperty("storyId").GetInt32()}");

        var again = await c.PostAsJsonAsync("/api/admin/stories", NewStory(url, "Twice"));
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        var confirmed = await c.PostAsJsonAsync("/api/admin/stories", NewStory(url, "Twice", confirm: true));
        Assert.Equal(HttpStatusCode.Created, confirmed.StatusCode);
    }

    [Fact]
    public async Task Scheduled_story_is_hidden_until_its_date()
    {
        var c = await f.AdminAsync();
        var r = await (await c.PostAsJsonAsync("/api/admin/stories", NewStory($"https://example.org/later/{Guid.NewGuid():N}", "Scheduled For Later", "Schedule"))).JsonAsync();
        Assert.Equal("Scheduled", r.GetProperty("status").GetString());
        Assert.DoesNotContain("Scheduled For Later", await (await c.GetAsync("/api/public/feed")).Content.ReadAsStringAsync());
        Assert.DoesNotContain("Scheduled For Later", await (await c.GetAsync("/api/public/homepage")).Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Invalid_urls_are_rejected()
    {
        var c = await f.AdminAsync();
        var r = await c.PostAsJsonAsync("/api/admin/stories", NewStory("javascript:alert(1)", "Bad"));
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }
}

[Collection("api")]
public class LayoutTests(ApiFactory f)
{
    [Fact]
    public async Task Draft_changes_are_invisible_until_published()
    {
        var c = await f.AdminAsync();
        var editor = await (await c.GetAsync("/api/admin/layout")).JsonAsync();
        var sections = editor.GetProperty("sections").EnumerateArray().Select(s => new
        {
            type = s.GetProperty("type").GetString(),
            slots = s.GetProperty("slots").EnumerateArray().Select(slot => slot.EnumerateArray().Select(i => new
            {
                itemType = i.GetProperty("itemType").GetString(),
                storyId = i.GetProperty("storyId").ValueKind == JsonValueKind.Number ? i.GetProperty("storyId").GetInt32() : (int?)null,
                advertisementId = i.GetProperty("advertisementId").ValueKind == JsonValueKind.Number ? i.GetProperty("advertisementId").GetInt32() : (int?)null,
                fontSize = i.GetProperty("fontSize").ValueKind == JsonValueKind.String ? i.GetProperty("fontSize").GetString() : null
            }).ToList()).ToList()
        }).ToList();

        var publicBefore = (await (await c.GetAsync("/api/public/homepage")).JsonAsync()).GetProperty("sections").GetArrayLength();

        // Move the lead story into a new final section in the draft.
        var lead = sections[0].slots[0][0];
        sections[0].slots[0].RemoveAt(0);
        sections.Add(new { type = (string?)"Full", slots = new[] { new[] { lead }.ToList() }.ToList() });
        var saved = await c.PutAsJsonAsync("/api/admin/layout", new { sections });
        Assert.True(saved.StatusCode == HttpStatusCode.OK, await saved.Content.ReadAsStringAsync());
        Assert.True((await saved.JsonAsync()).GetProperty("hasUnpublishedChanges").GetBoolean());

        var publicStill = await (await c.GetAsync("/api/public/homepage")).JsonAsync();
        Assert.Equal(publicBefore, publicStill.GetProperty("sections").GetArrayLength());

        var preview = await (await c.GetAsync("/api/public/homepage?preview=draft")).JsonAsync();
        Assert.True(preview.GetProperty("isPreview").GetBoolean());
        var anonPreview = await (await f.CreateSession().GetAsync("/api/public/homepage?preview=draft")).JsonAsync();
        Assert.False(anonPreview.GetProperty("isPreview").GetBoolean());

        Assert.True((await c.PostAsync("/api/admin/layout/publish", null)).IsSuccessStatusCode);
        var after = await (await c.GetAsync("/api/public/homepage")).JsonAsync();
        var last = after.GetProperty("sections").EnumerateArray().Last();
        Assert.Equal(lead.storyId, last.GetProperty("slots")[0].GetProperty("items")[0].GetProperty("story").GetProperty("id").GetInt32());

        // Restore the lead to the top and publish again.
        Assert.True((await c.PostAsJsonAsync("/api/admin/layout/lead", new { storyId = lead.storyId })).IsSuccessStatusCode);
        Assert.True((await c.PostAsync("/api/admin/layout/publish", null)).IsSuccessStatusCode);
    }

    [Fact]
    public async Task Layout_rejects_unknown_items()
    {
        var c = await f.AdminAsync();
        var r = await c.PutAsJsonAsync("/api/admin/layout", new { sections = new[] { new { type = "Full", slots = new[] { new[] { new { itemType = "Story", storyId = (int?)999999, advertisementId = (int?)null, fontSize = (string?)null } } } } } });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }
}

[Collection("api")]
public class SubmissionTests(ApiFactory f)
{
    private static async Task<string> TokenAsync(HttpClient c) =>
        (await (await c.GetAsync("/api/public/submissions/token")).JsonAsync()).GetProperty("token").GetString()!;

    [Fact]
    public async Task Reader_submission_flows_through_review_to_publication()
    {
        var reader = f.CreateSession();
        var token = await TokenAsync(reader);
        await Task.Delay(3200);
        var url = $"https://example.org/reader/{Guid.NewGuid():N}";
        var r = await reader.PostAsJsonAsync("/api/public/submissions", new { url, suggestedHeadline = "Reader Sent Good News", contributorName = "Pat", comments = "Lovely", allowNameDisplay = true, website = "", formToken = token });
        var result = await r.JsonAsync();
        Assert.True(result.GetProperty("accepted").GetBoolean());
        Assert.Equal("Thank you for sharing some good news! Our editor will review your submission before publication.", result.GetProperty("message").GetString());

        // Nothing is published automatically.
        Assert.DoesNotContain("Reader Sent Good News", await (await reader.GetAsync("/api/public/feed")).Content.ReadAsStringAsync());

        var admin = await f.AdminAsync();
        var list = await (await admin.GetAsync("/api/admin/submissions?status=Pending&pageSize=100")).JsonAsync();
        var sub = list.GetProperty("items").EnumerateArray().First(s => s.GetProperty("originalUrl").GetString()!.Contains(url[^32..]));
        var id = sub.GetProperty("submissionId").GetInt32();

        var approved = await (await admin.PostAsJsonAsync($"/api/admin/submissions/{id}/status", new { status = "Approved", adminNotes = "ok" })).JsonAsync();
        Assert.Equal("Approved", approved.GetProperty("status").GetString());

        var published = await admin.PostAsJsonAsync($"/api/admin/submissions/{id}/publish", new
        {
            headline = "Reader Sent Good News", originalArticleUrl = url, newsSource = "Reader Gazette", headlineType = "Standard", fontSize = "Medium",
            publishAction = "PublishNow", addToHomepage = true, confirmDuplicate = false, submittedBy = "Pat", showContributorName = true
        });
        Assert.Equal(HttpStatusCode.OK, published.StatusCode);
        Assert.Contains("Reader Sent Good News", await (await reader.GetAsync("/api/public/feed")).Content.ReadAsStringAsync());
        var after = await (await admin.GetAsync($"/api/admin/submissions/{id}")).JsonAsync();
        Assert.Equal("Published", after.GetProperty("status").GetString());
    }

    [Fact]
    public async Task Rejected_and_spam_submissions_are_tracked()
    {
        var reader = f.CreateSession();
        var token = await TokenAsync(reader);
        await Task.Delay(3200);
        var url = $"https://example.org/spam/{Guid.NewGuid():N}";
        await reader.PostAsJsonAsync("/api/public/submissions", new { url, allowNameDisplay = false, website = "", formToken = token });
        var admin = await f.AdminAsync();
        var sub = (await (await admin.GetAsync("/api/admin/submissions?status=Pending&pageSize=100")).JsonAsync())
            .GetProperty("items").EnumerateArray().First(s => s.GetProperty("originalUrl").GetString()!.Contains(url[^32..]));
        var id = sub.GetProperty("submissionId").GetInt32();
        Assert.Equal("Rejected", (await (await admin.PostAsJsonAsync($"/api/admin/submissions/{id}/status", new { status = "Rejected" })).JsonAsync()).GetProperty("status").GetString());
        Assert.Equal("Spam", (await (await admin.PostAsJsonAsync($"/api/admin/submissions/{id}/status", new { status = "Spam" })).JsonAsync()).GetProperty("status").GetString());
    }

    [Fact]
    public async Task Bots_honeypots_and_instant_posts_are_not_stored()
    {
        var admin = await f.AdminAsync();
        int Pending(JsonElement c) => c.GetProperty("pending").GetInt32();
        var before = Pending(await (await admin.GetAsync("/api/admin/submissions/counts")).JsonAsync());

        var reader = f.CreateSession();
        var token = await TokenAsync(reader);
        // Too fast.
        await reader.PostAsJsonAsync("/api/public/submissions", new { url = "https://example.org/fast", allowNameDisplay = false, website = "", formToken = token });
        await Task.Delay(3200);
        // Honeypot filled: looks accepted to the bot, but nothing is stored.
        var honey = await reader.PostAsJsonAsync("/api/public/submissions", new { url = "https://example.org/honey", allowNameDisplay = false, website = "http://spam.example", formToken = token });
        Assert.True(honey.IsSuccessStatusCode);
        // Forged token.
        var forged = await reader.PostAsJsonAsync("/api/public/submissions", new { url = "https://example.org/forged", allowNameDisplay = false, website = "", formToken = "forged" });
        Assert.False(forged.IsSuccessStatusCode);

        var after = Pending(await (await admin.GetAsync("/api/admin/submissions/counts")).JsonAsync());
        Assert.Equal(before, after);
    }
}

[Collection("api")]
public class TrackingAndAdTests(ApiFactory f)
{
    [Fact]
    public async Task Story_redirect_goes_only_to_the_stored_url()
    {
        var c = f.CreateSession();
        var r = await c.GetAsync("/api/redirect/story/1?url=https://evil.example");
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        Assert.StartsWith("https://example.com/demo/", r.Headers.Location!.ToString());
        var missing = await c.GetAsync("/api/redirect/story/987654");
        Assert.Equal("/", missing.Headers.Location!.ToString());
    }

    [Fact]
    public async Task Clicks_are_counted_and_rapid_repeats_marked_invalid()
    {
        var admin = await f.AdminAsync();
        var before = await (await admin.GetAsync("/api/admin/analytics/summary?range=today")).JsonAsync();
        var visitor = f.CreateSession();
        await visitor.GetAsync("/api/redirect/story/2");
        await visitor.GetAsync("/api/redirect/story/2"); // within 30 seconds: invalid
        var after = await (await admin.GetAsync("/api/admin/analytics/summary?range=today")).JsonAsync();
        Assert.Equal(before.GetProperty("storyClicksRaw").GetInt64() + 2, after.GetProperty("storyClicksRaw").GetInt64());
        Assert.Equal(before.GetProperty("storyClicksValid").GetInt64() + 1, after.GetProperty("storyClicksValid").GetInt64());

        var bot = f.CreateSession();
        bot.DefaultRequestHeaders.UserAgent.Clear();
        bot.DefaultRequestHeaders.UserAgent.ParseAdd("Googlebot/2.1");
        await bot.GetAsync("/api/redirect/story/2");
        var afterBot = await (await admin.GetAsync("/api/admin/analytics/summary?range=today")).JsonAsync();
        Assert.Equal(after.GetProperty("storyClicksValid").GetInt64(), afterBot.GetProperty("storyClicksValid").GetInt64());

        var csv = await admin.GetAsync("/api/admin/analytics/export?type=daily&range=last7");
        Assert.Equal("text/csv", csv.Content.Headers.ContentType!.MediaType);
    }

    [Fact]
    public async Task Ad_scheduling_and_click_redirect()
    {
        var admin = await f.AdminAsync();
        var future = await admin.PostAsJsonAsync("/api/admin/advertisements", new
        {
            advertisementName = "Future Ad", advertiserName = "Tomorrow Co", template = "Classic", headline = "Coming Soon", destinationUrl = "https://tomorrow.example.com/",
            startDate = DateTime.UtcNow.AddDays(3), displayOrder = 1, columnSpan = 1, isActive = true, addToHomepage = true
        });
        Assert.True(future.StatusCode == HttpStatusCode.Created, await future.Content.ReadAsStringAsync());
        var ad = await future.JsonAsync();
        Assert.Equal("Scheduled", ad.GetProperty("status").GetString());
        Assert.DoesNotContain("Coming Soon", await (await admin.GetAsync("/api/public/homepage")).Content.ReadAsStringAsync());
        // A link to a scheduled ad (e.g. a stale page) still goes to the stored destination, but no click is counted.
        var before = (await (await admin.GetAsync("/api/admin/analytics/summary?range=today")).JsonAsync()).GetProperty("adClicksRaw").GetInt64();
        var early = await f.CreateSession().GetAsync($"/api/redirect/advertisement/{ad.GetProperty("advertisementId").GetInt32()}");
        Assert.Equal("https://tomorrow.example.com/", early.Headers.Location!.ToString());
        var after = (await (await admin.GetAsync("/api/admin/analytics/summary?range=today")).JsonAsync()).GetProperty("adClicksRaw").GetInt64();
        Assert.Equal(before, after);

        var ads = await (await admin.GetAsync("/api/admin/advertisements")).JsonAsync();
        var running = ads.EnumerateArray().First(a => a.GetProperty("status").GetString() == "Running"
            && !a.GetProperty("destinationUrl").GetString()!.Contains("iehappynews.com"));
        var click = await f.CreateSession().GetAsync($"/api/redirect/advertisement/{running.GetProperty("advertisementId").GetInt32()}");
        Assert.Equal(running.GetProperty("destinationUrl").GetString(), click.Headers.Location!.ToString());

        // House ads that point at one of the site's own domains go to that page on the
        // visitor's current host, so they work before the primary domain is live.
        var house = ads.EnumerateArray().First(a => a.GetProperty("status").GetString() == "Running"
            && a.GetProperty("destinationUrl").GetString() == "https://iehappynews.com/submit-story");
        var houseClick = await f.CreateSession().GetAsync($"/api/redirect/advertisement/{house.GetProperty("advertisementId").GetInt32()}");
        Assert.Equal(HttpStatusCode.Redirect, houseClick.StatusCode);
        Assert.Equal("/submit-story", houseClick.Headers.Location!.ToString());

        var bad = await admin.PostAsJsonAsync("/api/admin/advertisements", new
        {
            advertisementName = "Bad", advertiserName = "Bad", template = "Classic", headline = "Bad", destinationUrl = "javascript:alert(1)", displayOrder = 1, columnSpan = 1, isActive = true
        });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
    }

    [Fact]
    public async Task Uploads_accept_real_images_only_and_are_served_safely()
    {
        var admin = await f.AdminAsync();
        static MultipartFormDataContent Form(byte[] bytes, string name, string type)
        {
            var form = new MultipartFormDataContent();
            var file = new ByteArrayContent(bytes);
            file.Headers.ContentType = new MediaTypeHeaderValue(type);
            form.Add(file, "file", name);
            form.Add(new StringContent("story"), "purpose");
            return form;
        }

        var fake = await admin.PostAsync("/api/admin/media", Form("<html><script>alert(1)</script></html>"u8.ToArray().Concat(new byte[64]).ToArray(), "evil.png", "image/png"));
        Assert.Equal(HttpStatusCode.BadRequest, fake.StatusCode);
        var aspx = await admin.PostAsync("/api/admin/media", Form("<%@ Page %>"u8.ToArray().Concat(new byte[64]).ToArray(), "shell.aspx", "image/jpeg"));
        Assert.Equal(HttpStatusCode.BadRequest, aspx.StatusCode);

        var ok = await admin.PostAsync("/api/admin/media", Form(BigPng(), "photo.png", "image/png"));
        Assert.True(ok.StatusCode == HttpStatusCode.OK, await ok.Content.ReadAsStringAsync());
        var media = await ok.JsonAsync();
        var path = media.GetProperty("url").GetString()!;
        Assert.Matches(@"^/media/[0-9a-f]{32}\.png$", path);

        var served = await f.CreateSession().GetAsync(path);
        Assert.Equal("image/png", served.Content.Headers.ContentType!.MediaType);
        Assert.Contains("nosniff", served.Headers.GetValues("X-Content-Type-Options"));
    }

    /// <summary>A valid 64×64 PNG (dimensions within the allowed range).</summary>
    internal static byte[] BigPng()
    {
        var png = new List<byte>();
        png.AddRange([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        void Chunk(string type, byte[] data)
        {
            var len = BitConverter.GetBytes(data.Length); Array.Reverse(len); png.AddRange(len);
            var td = System.Text.Encoding.ASCII.GetBytes(type).Concat(data).ToArray();
            png.AddRange(td);
            var crc = BitConverter.GetBytes(Crc32(td)); Array.Reverse(crc); png.AddRange(crc);
        }
        Chunk("IHDR", [0, 0, 0, 64, 0, 0, 0, 64, 8, 0, 0, 0, 0]);
        var raw = new byte[64 * 65];
        using var ms = new MemoryStream();
        using (var z = new System.IO.Compression.ZLibStream(ms, System.IO.Compression.CompressionLevel.Optimal, true)) z.Write(raw);
        Chunk("IDAT", ms.ToArray());
        Chunk("IEND", []);
        return png.ToArray();
    }

    private static uint Crc32(byte[] data)
    {
        uint crc = 0xFFFFFFFF;
        foreach (var b in data)
        {
            crc ^= b;
            for (var k = 0; k < 8; k++) crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320 : crc >> 1;
        }
        return ~crc;
    }
}

[Collection("api")]
public class TenantIsolationTests(ApiFactory f)
{
    [Fact]
    public async Task Each_hostname_sees_only_its_own_newspaper()
    {
        var first = await (await f.CreateSession().GetAsync("/api/public/site")).JsonAsync();
        var second = await (await f.CreateSession(ApiFactory.SecondHost).GetAsync("/api/public/site")).JsonAsync();
        Assert.Equal("IE Happy News", first.GetProperty("websiteName").GetString());
        Assert.Equal("Second Town Gazette", second.GetProperty("websiteName").GetString());

        var secondFeed = await (await f.CreateSession(ApiFactory.SecondHost).GetAsync("/api/public/feed")).Content.ReadAsStringAsync();
        Assert.DoesNotContain("Riverside Neighbors", secondFeed);

        // Story #1 belongs to IE Happy News: on the second host it does not exist.
        var redirect = await f.CreateSession(ApiFactory.SecondHost).GetAsync("/api/redirect/story/1");
        Assert.Equal("/", redirect.Headers.Location!.ToString());
    }

    [Fact]
    public async Task Unknown_hostnames_are_refused()
    {
        var r = await f.CreateSession("unknown.example").GetAsync("/api/public/site");
        Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
    }

    [Fact]
    public async Task An_administrator_of_one_site_cannot_manage_another()
    {
        var admin = await f.AdminAsync();
        var auth = await admin.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.OK, auth.StatusCode);

        // Re-use the same authentication cookie against the second newspaper's hostname.
        var cookieHeader = string.Join("; ", GetCookies(admin));
        var other = f.CreateClient(new() { BaseAddress = new Uri($"http://{ApiFactory.SecondHost}"), HandleCookies = false });
        var req = new HttpRequestMessage(HttpMethod.Get, "/api/admin/stories");
        req.Headers.Add("Cookie", cookieHeader);
        var r = await other.SendAsync(req);
        Assert.True(r.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized, $"Expected 401/403 but got {(int)r.StatusCode}");

        // Also cannot sign in to the second site with the first site's account.
        var login = await f.CreateSession(ApiFactory.SecondHost).PostAsJsonAsync("/api/auth/login", new { email = ApiFactory.AdminEmail, password = ApiFactory.AdminPassword, rememberMe = false });
        Assert.False(login.IsSuccessStatusCode);
    }

    private IEnumerable<string> GetCookies(HttpClient client)
    {
        // The session client's cookie jar is internal; log in again capturing Set-Cookie headers instead.
        var raw = f.CreateClient(new() { BaseAddress = new Uri("http://localhost"), HandleCookies = false });
        var csrf = raw.GetAsync("/api/auth/csrf").GetAwaiter().GetResult();
        var jar = csrf.Headers.GetValues("Set-Cookie").Select(v => v.Split(';')[0]).ToList();
        var xsrf = jar.First(c => c.StartsWith("XSRF-TOKEN=")).Substring("XSRF-TOKEN=".Length);
        var req = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login") { Content = JsonContent.Create(new { email = ApiFactory.AdminEmail, password = ApiFactory.AdminPassword, rememberMe = false }) };
        req.Headers.Add("Cookie", string.Join("; ", jar));
        req.Headers.Add("X-XSRF-TOKEN", Uri.UnescapeDataString(xsrf));
        req.Headers.UserAgent.ParseAdd(ApiFactory.UserAgent);
        var login = raw.SendAsync(req).GetAwaiter().GetResult();
        login.EnsureSuccessStatusCode();
        return login.Headers.GetValues("Set-Cookie").Select(v => v.Split(';')[0]).Where(c => c.StartsWith(".IEHN.Auth"));
    }
}
