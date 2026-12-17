using IEHappyNews.Core.Utilities;
using IEHappyNews.Infrastructure.Services;

namespace IEHappyNews.Tests;

public class UrlNormalizerTests
{
    [Theory]
    // The normalized key is scheme-less on purpose, so http:// and https:// copies of one article collide.
    [InlineData("https://www.Example.com/News/Story/", "example.com/News/Story")]
    [InlineData("http://example.com/story?utm_source=fb&utm_medium=x&id=5", "example.com/story?id=5")]
    [InlineData("https://example.com:443/story#comments", "example.com/story")]
    [InlineData("https://m.example.com/story/amp", "example.com/story")]
    [InlineData("https://example.com//a//b/index.html", "example.com/a/b")]
    [InlineData("https://example.com/s?b=2&a=1&fbclid=abc", "example.com/s?a=1&b=2")]
    public void Equivalent_urls_normalize_to_the_same_value(string input, string expected)
        => Assert.Equal(expected, UrlNormalizer.Normalize(input));

    [Fact]
    public void Tracking_variants_of_one_article_collide()
    {
        var a = UrlNormalizer.Normalize("https://www.pe.com/2026/12/01/good-news/?utm_campaign=share");
        var b = UrlNormalizer.Normalize("http://pe.com/2026/12/01/good-news");
        Assert.Equal(a, b);
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("ftp://example.com/file")]
    [InlineData("https://user:pass@example.com/")]
    [InlineData("http://localhost/admin")]
    [InlineData("http://127.0.0.1/")]
    [InlineData("http://192.168.1.10/")]
    [InlineData("http://10.0.0.5/")]
    [InlineData("http://printer.local/")]
    [InlineData("")]
    public void Unsafe_or_private_urls_are_rejected(string input)
        => Assert.False(UrlNormalizer.TryValidatePublicUrl(input, out _, out _));

    [Fact]
    public void Missing_scheme_defaults_to_https()
    {
        Assert.True(UrlNormalizer.TryValidatePublicUrl("example.com/story", out var uri, out _));
        Assert.Equal("https", uri!.Scheme);
    }
}

public class ImageInspectorTests
{
    // 1x1 transparent PNG.
    public static readonly byte[] TinyPng = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==");

    [Fact]
    public void Png_is_detected_with_dimensions()
    {
        var info = ImageInspector.Inspect(TinyPng);
        Assert.NotNull(info);
        Assert.Equal("image/png", info!.ContentType);
        Assert.Equal(1, info.Width);
        Assert.Equal(1, info.Height);
    }

    [Fact]
    public void Executable_renamed_as_image_is_rejected()
    {
        var exe = new byte[64];
        exe[0] = (byte)'M'; exe[1] = (byte)'Z';
        Assert.Null(ImageInspector.Inspect(exe));
    }

    [Fact]
    public void Html_or_svg_is_rejected()
        => Assert.Null(ImageInspector.Inspect("<svg xmlns='http://www.w3.org/2000/svg'><script>alert(1)</script></svg>"u8.ToArray()));
}

public class TextAndTrafficTests
{
    [Theory]
    [InlineData("Local Heroes", "local-heroes")]
    [InlineData("  San Bernardino County! ", "san-bernardino-county")]
    [InlineData("Café & Bakery", "cafe-bakery")]
    public void Slugify(string input, string expected) => Assert.Equal(expected, TextHelpers.Slugify(input));

    [Theory]
    [InlineData("Googlebot/2.1 (+http://www.google.com/bot.html)", true)]
    [InlineData("Mozilla/5.0 HeadlessChrome/120", true)]
    [InlineData("curl/8.0", true)]
    [InlineData("", true)]
    [InlineData("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 Chrome/140.0 Safari/537.36", false)]
    public void Bot_detection(string ua, bool isBot) => Assert.Equal(isBot, TrafficClassifier.IsBot(ua));
}
