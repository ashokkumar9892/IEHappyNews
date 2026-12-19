using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using IEHappyNews.Core.Utilities;
using Xunit;

namespace IEHappyNews.Tests;

public class AttachmentInspectorTests
{
    internal static byte[] Zip(params string[] entries)
    {
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, true))
            foreach (var e in entries) { using var w = new StreamWriter(zip.CreateEntry(e).Open()); w.Write("<x/>"); }
        return ms.ToArray();
    }

    [Fact]
    public void Manuscripts_are_recognised_by_content()
    {
        Assert.Equal(".pdf", AttachmentInspector.Inspect("%PDF-1.7 hello"u8.ToArray(), "x.exe")!.Extension);
        Assert.Equal(".docx", AttachmentInspector.Inspect(Zip("[Content_Types].xml", "word/document.xml"), "story.docx")!.Extension);
        Assert.Equal(".txt", AttachmentInspector.Inspect("Once upon a time\r\n"u8.ToArray(), "story.txt")!.Extension);
        Assert.Equal(".txt", AttachmentInspector.Inspect([0xFF, 0xFE, .. Encoding.Unicode.GetBytes("Hello")], "story.txt")!.Extension);
    }

    [Fact]
    public void Everything_else_is_refused()
    {
        Assert.Null(AttachmentInspector.Inspect("MZ program"u8.ToArray(), "story.pdf"));
        Assert.Null(AttachmentInspector.Inspect("<script>alert(1)</script>"u8.ToArray(), "page.html"));
        Assert.Null(AttachmentInspector.Inspect([0x4D, 0x5A, 0x00, 0x01], "story.txt"));
        Assert.Null(AttachmentInspector.Inspect(Zip("run.exe"), "story.docx"));
        Assert.Null(AttachmentInspector.Inspect(Zip("[Content_Types].xml", "word/document.xml", "word/vbaProject.bin"), "macro.docx"));
        Assert.Null(AttachmentInspector.Inspect("PK not really a zip"u8.ToArray(), "story.docx"));
    }
}

[Collection("api")]
public class AttachmentTests(ApiFactory f)
{
    private static async Task<HttpResponseMessage> SendAsync(HttpClient reader, string headline, string? url, params (string Name, byte[] Bytes)[] files)
    {
        var token = (await (await reader.GetAsync("/api/public/submissions/token")).JsonAsync()).GetProperty("token").GetString()!;
        await Task.Delay(3200);
        var form = new MultipartFormDataContent
        {
            { new StringContent(headline), "suggestedHeadline" }, { new StringContent("Dorothy"), "contributorName" },
            { new StringContent("true"), "allowNameDisplay" }, { new StringContent(""), "website" }, { new StringContent(token), "formToken" }
        };
        if (url != null) form.Add(new StringContent(url), "url");
        foreach (var x in files) form.Add(new ByteArrayContent(x.Bytes), "files", x.Name);
        return await reader.PostAsync("/api/public/submissions/with-files", form);
    }

    private static async Task<JsonElement?> FindAsync(HttpClient admin, string headline)
    {
        var items = (await (await admin.GetAsync("/api/admin/submissions?pageSize=100")).JsonAsync()).GetProperty("items").EnumerateArray();
        foreach (var s in items) if (s.GetProperty("suggestedHeadline").GetString() == headline) return s;
        return null;
    }

    [Fact]
    public async Task Own_story_with_photo_is_private_until_the_editor_prints_it()
    {
        var reader = f.CreateSession();
        var headline = $"My own story {Guid.NewGuid():N}";
        var pdf = "%PDF-1.4 my manuscript"u8.ToArray();
        var photo = TrackingAndAdTests.BigPng();
        var sent = await SendAsync(reader, headline, null, ("..\\my story.exe", pdf), ("porch.png", photo));
        Assert.True(sent.IsSuccessStatusCode, await sent.Content.ReadAsStringAsync());
        Assert.True((await sent.JsonAsync()).GetProperty("accepted").GetBoolean());

        var admin = await f.AdminAsync();
        var sub = (await FindAsync(admin, headline))!.Value;
        var id = sub.GetProperty("submissionId").GetInt32();
        Assert.Equal("", sub.GetProperty("originalUrl").GetString());
        var files = sub.GetProperty("attachments").EnumerateArray().ToList();
        Assert.Equal(2, files.Count);
        Assert.EndsWith(".pdf", files[0].GetProperty("fileName").GetString());   // named after what it is, not what it claimed to be
        Assert.True(files[1].GetProperty("isImage").GetBoolean());

        // The editor can download the manuscript; it is never shown in the page.
        var pdfUrl = files[0].GetProperty("url").GetString()!;
        var download = await admin.GetAsync(pdfUrl);
        Assert.Equal(pdf, await download.Content.ReadAsByteArrayAsync());
        Assert.Equal("attachment", download.Content.Headers.ContentDisposition!.DispositionType);

        // Nobody else can: not visitors, not another website, not through a different submission, not in the media library.
        var photoUrl = files[1].GetProperty("url").GetString()!;
        Assert.Equal(HttpStatusCode.Unauthorized, (await reader.GetAsync(photoUrl)).StatusCode);
        Assert.False((await f.CreateSession(ApiFactory.SecondHost).GetAsync(photoUrl)).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync(photoUrl.Replace($"/{id}/", $"/{id + 9999}/"))).StatusCode);
        Assert.DoesNotContain("porch.png", await (await admin.GetAsync("/api/admin/media")).Content.ReadAsStringAsync());
        foreach (var stored in f.StoredNamesFor(id)) Assert.Equal(HttpStatusCode.NotFound, (await reader.GetAsync("/media/" + stored)).StatusCode);

        // A link is still needed to publish, and printing the photo makes a public copy.
        var story = new Dictionary<string, object?>
        {
            ["headline"] = headline, ["newsSource"] = "Our readers", ["headlineType"] = "Standard", ["fontSize"] = "Medium", ["publishAction"] = "PublishNow",
            ["addToHomepage"] = false, ["confirmDuplicate"] = false
        };
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync($"/api/admin/submissions/{id}/publish", story)).StatusCode);
        var copy = await (await admin.PostAsync(photoUrl + "/use-as-photo", null)).JsonAsync();
        story["imageUrl"] = copy.GetProperty("url").GetString();
        story["originalArticleUrl"] = $"https://example.org/own/{Guid.NewGuid():N}";
        var published = await admin.PostAsJsonAsync($"/api/admin/submissions/{id}/publish", story);
        Assert.True(published.IsSuccessStatusCode, await published.Content.ReadAsStringAsync());
        Assert.Equal(photo, await (await reader.GetAsync(copy.GetProperty("url").GetString())).Content.ReadAsByteArrayAsync());

        // Deleting removes the file itself.
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(pdfUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync(pdfUrl)).StatusCode);
    }

    [Fact]
    public async Task Bad_files_store_nothing()
    {
        var reader = f.CreateSession();
        var admin = await f.AdminAsync();
        var headline = $"Bad files {Guid.NewGuid():N}";
        var good = ("ok.txt", "fine"u8.ToArray());

        var fake = await SendAsync(reader, headline, null, good, ("photo.jpg", "<html>not a photo</html>"u8.ToArray()));
        Assert.Equal(HttpStatusCode.BadRequest, fake.StatusCode);
        Assert.Contains("\"files\"", await fake.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(reader, headline, null, good, good, good, good)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(reader, headline, null, ("big.txt", Enumerable.Repeat((byte)'a', 8 * 1024 * 1024 + 1).ToArray()))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(reader, headline, "javascript:alert(1)", good)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(reader, headline, null)).StatusCode);   // neither a link nor a file
        Assert.Null(await FindAsync(admin, headline));
    }
}
