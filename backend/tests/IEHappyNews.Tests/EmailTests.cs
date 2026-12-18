using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;

namespace IEHappyNews.Tests;

[Collection("api")]
public partial class EmailTests(ApiFactory f)
{
    private const string OldPassword = "Old-Password-42x";
    private const string NewPassword = "Brand-New-Pass-77";

    [GeneratedRegex("[A-Z0-9]{4}-[A-Z0-9]{4}")]
    private static partial Regex CodePattern();

    private async Task<(string Id, string Email)> NewEditorAsync()
    {
        var email = $"editor-{Guid.NewGuid():N}@tests.local";
        var admin = await f.AdminAsync();
        var r = await admin.PostAsJsonAsync("/api/admin/users", new { email, displayName = "Editor", password = OldPassword, role = "Editor" });
        r.EnsureSuccessStatusCode();
        return ((await r.JsonAsync()).GetProperty("userId").GetString()!, email);
    }

    private async Task<string> RequestCodeAsync(HttpClient c, string email)
    {
        Assert.Equal(HttpStatusCode.Accepted, (await c.PostAsJsonAsync("/api/auth/forgot-password", new { email })).StatusCode);
        var mail = await f.Mail.WaitAsync(m => m.To == email && m.Subject.Contains("password reset code"));
        Assert.NotNull(mail);
        return CodePattern().Match(mail.Body).Value;
    }

    private static Task<HttpResponseMessage> ResetAsync(HttpClient c, string email, string code, string newPassword = NewPassword) =>
        c.PostAsJsonAsync("/api/auth/reset-password", new { email, code, newPassword });

    private async Task<bool> CanSignInAsync(string email, string password, string host = "localhost") =>
        (await f.CreateSession(host).PostAsJsonAsync("/api/auth/login", new { email, password, rememberMe = false })).IsSuccessStatusCode;

    private static string WrongCode(string code) => (code[0] == 'A' ? "B" : "A") + code[1..];

    [Fact]
    public async Task Forgotten_password_is_reset_with_a_code_that_works_once()
    {
        var (_, email) = await NewEditorAsync();
        var c = f.CreateSession();
        var code = await RequestCodeAsync(c, email);

        // A weak password is refused without using up the code.
        Assert.Equal(HttpStatusCode.BadRequest, (await ResetAsync(c, email, code, "short")).StatusCode);
        // People type codes in lower case and without the dash.
        Assert.Equal(HttpStatusCode.NoContent, (await ResetAsync(c, email, code.ToLowerInvariant().Replace("-", " "))).StatusCode);

        Assert.True(await CanSignInAsync(email, NewPassword));
        Assert.False(await CanSignInAsync(email, OldPassword));
        Assert.Equal(HttpStatusCode.BadRequest, (await ResetAsync(c, email, code, "Another-Pass-88")).StatusCode);
    }

    [Fact]
    public async Task Reset_unlocks_an_account_locked_by_wrong_passwords()
    {
        var (_, email) = await NewEditorAsync();
        for (var i = 0; i < 5; i++) Assert.False(await CanSignInAsync(email, "Wrong-Password-1"));
        Assert.False(await CanSignInAsync(email, OldPassword)); // locked
        var c = f.CreateSession();
        Assert.Equal(HttpStatusCode.NoContent, (await ResetAsync(c, email, await RequestCodeAsync(c, email))).StatusCode);
        Assert.True(await CanSignInAsync(email, NewPassword));
    }

    [Fact]
    public async Task Five_wrong_codes_cancel_the_code()
    {
        var (_, email) = await NewEditorAsync();
        var c = f.CreateSession();
        var code = await RequestCodeAsync(c, email);
        for (var i = 0; i < 5; i++) Assert.Equal(HttpStatusCode.BadRequest, (await ResetAsync(c, email, WrongCode(code))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await ResetAsync(c, email, code)).StatusCode);
        Assert.True(await CanSignInAsync(email, OldPassword));
    }

    [Fact]
    public async Task Unknown_deactivated_and_other_site_accounts_look_the_same_and_get_no_email()
    {
        var (id, inactive) = await NewEditorAsync();
        var (_, otherSite) = await NewEditorAsync();
        var admin = await f.AdminAsync();
        (await admin.PutAsJsonAsync($"/api/admin/users/{id}", new { displayName = "Editor", role = "Editor", isActive = false })).EnsureSuccessStatusCode();

        var unknown = $"nobody-{Guid.NewGuid():N}@tests.local";
        foreach (var (host, email) in new[] { ("localhost", unknown), ("localhost", inactive), (ApiFactory.SecondHost, otherSite) })
        {
            var c = f.CreateSession(host);
            Assert.Equal(HttpStatusCode.Accepted, (await c.PostAsJsonAsync("/api/auth/forgot-password", new { email })).StatusCode);
            var r = await ResetAsync(c, email, "ABCD-2345");
            Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
            Assert.Contains("not correct or has expired", await r.Content.ReadAsStringAsync());
        }
        Assert.Null(await f.Mail.WaitAsync(m => m.To == unknown || m.To == inactive || m.To == otherSite, 700));
    }

    [Fact]
    public async Task Reset_requests_need_the_csrf_token()
    {
        var raw = f.CreateClient();
        Assert.False((await raw.PostAsJsonAsync("/api/auth/forgot-password", new { email = ApiFactory.AdminEmail })).IsSuccessStatusCode);
    }

    private async Task<(string Url, bool Accepted)> SubmitStoryAsync()
    {
        var reader = f.CreateSession();
        var token = (await (await reader.GetAsync("/api/public/submissions/token")).JsonAsync()).GetProperty("token").GetString();
        await Task.Delay(3200);
        var url = $"https://example.org/alert/{Guid.NewGuid():N}";
        var r = await reader.PostAsJsonAsync("/api/public/submissions", new { url, suggestedHeadline = "Alert me", contributorName = "Pat", allowNameDisplay = false, website = "", formToken = token });
        r.EnsureSuccessStatusCode();
        return (url, (await r.JsonAsync()).GetProperty("accepted").GetBoolean());
    }

    [Fact]
    public async Task New_submission_emails_the_editors_but_never_the_readers_request_fails()
    {
        var (url, accepted) = await SubmitStoryAsync();
        Assert.True(accepted);
        var mail = await f.Mail.WaitAsync(m => m.To == ApiFactory.AdminEmail && m.Body.Contains(url));
        Assert.NotNull(mail);
        Assert.Contains("new story submitted", mail.Subject);
        Assert.Contains("Alert me", mail.Body);

        // A broken mail server must not stop readers from sending stories.
        f.Mail.Fail = true;
        try { Assert.True((await SubmitStoryAsync()).Accepted); await Task.Delay(300); }
        finally { f.Mail.Fail = false; }
    }

    [Fact]
    public async Task Without_email_settings_the_features_are_off_and_submissions_still_work()
    {
        f.Mail.IsConfigured = false;
        try
        {
            var c = f.CreateSession();
            Assert.False((await (await c.GetAsync("/api/auth/setup-status")).JsonAsync()).GetProperty("passwordResetAvailable").GetBoolean());
            Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsJsonAsync("/api/auth/forgot-password", new { email = ApiFactory.AdminEmail })).StatusCode);
            var (url, accepted) = await SubmitStoryAsync();
            Assert.True(accepted);
            Assert.Null(await f.Mail.WaitAsync(m => m.Body.Contains(url), 500));
        }
        finally { f.Mail.IsConfigured = true; }
    }
}
