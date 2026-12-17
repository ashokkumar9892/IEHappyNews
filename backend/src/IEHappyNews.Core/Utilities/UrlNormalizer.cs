using System.Net;
using System.Net.Sockets;
using System.Text;

namespace IEHappyNews.Core.Utilities;

/// <summary>
/// Normalizes article URLs so the same story is recognized even when shared with
/// tracking parameters, different casing, fragments or www/http variations.
/// </summary>
public static class UrlNormalizer
{
    private static readonly HashSet<string> TrackingParams = new(StringComparer.OrdinalIgnoreCase)
    {
        "fbclid", "gclid", "dclid", "gbraid", "wbraid", "msclkid", "yclid", "twclid", "ttclid", "li_fat_id",
        "igshid", "igsh", "mc_cid", "mc_eid", "_ga", "_gl", "_hsenc", "_hsmi", "mkt_tok", "oly_anon_id", "oly_enc_id",
        "vero_id", "rb_clickid", "s_cid", "cmpid", "ocid", "ito", "ref_src", "ref_url", "share", "sh", "smid",
        "taid", "sr_share", "spm", "at_medium", "at_campaign", "at_custom1", "at_custom2", "at_custom3", "at_custom4"
    };

    public const int MaxUrlLength = 2000;

    /// <summary>Validates that a user-supplied URL is a safe, public http(s) address. Returns the parsed Uri.</summary>
    public static bool TryValidatePublicUrl(string? input, out Uri? uri, out string error)
    {
        uri = null;
        error = "";
        var value = input?.Trim() ?? "";
        if (value.Length == 0) { error = "A URL is required."; return false; }
        if (value.Length > MaxUrlLength) { error = "The URL is too long."; return false; }
        if (!value.Contains("://", StringComparison.Ordinal)) value = "https://" + value;
        if (!Uri.TryCreate(value, UriKind.Absolute, out var parsed)) { error = "Please enter a valid web address."; return false; }
        if (parsed.Scheme != Uri.UriSchemeHttp && parsed.Scheme != Uri.UriSchemeHttps) { error = "Only http and https links are allowed."; return false; }
        if (!string.IsNullOrEmpty(parsed.UserInfo)) { error = "Links containing user names or passwords are not allowed."; return false; }
        var host = parsed.IdnHost.ToLowerInvariant();
        if (host.Length == 0 || !host.Contains('.')) { error = "Please enter a full web address, such as https://example.com/story."; return false; }
        if (host == "localhost" || host.EndsWith(".localhost") || host.EndsWith(".local") || host.EndsWith(".internal"))
        { error = "Private network addresses are not allowed."; return false; }
        if (IPAddress.TryParse(host.Trim('[', ']'), out var ip) && IsPrivate(ip))
        { error = "Private network addresses are not allowed."; return false; }
        uri = parsed;
        return true;
    }

    private static bool IsPrivate(IPAddress ip)
    {
        if (IPAddress.IsLoopback(ip)) return true;
        if (ip.AddressFamily == AddressFamily.InterNetwork)
        {
            var b = ip.GetAddressBytes();
            return b[0] == 10 || b[0] == 127 || b[0] == 0 || (b[0] == 169 && b[1] == 254) ||
                   (b[0] == 172 && b[1] >= 16 && b[1] <= 31) || (b[0] == 192 && b[1] == 168) ||
                   (b[0] == 100 && b[1] >= 64 && b[1] <= 127);
        }
        return ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal || ip.IsIPv6UniqueLocal || ip.Equals(IPAddress.IPv6Any);
    }

    /// <summary>
    /// Produces the comparison key for duplicate detection:
    /// lower-case host without "www.", no scheme, no default port, no fragment, no tracking
    /// parameters, remaining parameters sorted, no trailing slash.
    /// </summary>
    public static string Normalize(string input)
    {
        if (!TryValidatePublicUrl(input, out var uri, out var error)) throw new AppValidationException("url", error);
        return Normalize(uri!);
    }

    public static string Normalize(Uri uri)
    {
        var host = uri.IdnHost.ToLowerInvariant().TrimEnd('.');
        if (host.StartsWith("www.", StringComparison.Ordinal)) host = host[4..];
        if (host.StartsWith("m.", StringComparison.Ordinal) && host.Count(c => c == '.') >= 2) host = host[2..];

        var sb = new StringBuilder(host);
        if (!uri.IsDefaultPort) sb.Append(':').Append(uri.Port);

        var path = uri.AbsolutePath;
        while (path.Contains("//", StringComparison.Ordinal)) path = path.Replace("//", "/", StringComparison.Ordinal);
        if (path.Length > 1) path = path.TrimEnd('/');
        if (path == "/") path = "";
        foreach (var suffix in new[] { "/amp", "/index.html", "/index.htm", "/index.php" })
        {
            if (path.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)) { path = path[..^suffix.Length]; break; }
        }
        sb.Append(path);

        var kept = new List<KeyValuePair<string, string>>();
        var query = uri.Query.TrimStart('?');
        if (query.Length > 0)
        {
            foreach (var part in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                var idx = part.IndexOf('=');
                var key = idx >= 0 ? part[..idx] : part;
                var val = idx >= 0 ? part[(idx + 1)..] : "";
                var decodedKey = Uri.UnescapeDataString(key.Replace('+', ' '));
                if (decodedKey.StartsWith("utm_", StringComparison.OrdinalIgnoreCase)) continue;
                if (TrackingParams.Contains(decodedKey)) continue;
                kept.Add(new(decodedKey, Uri.UnescapeDataString(val.Replace('+', ' '))));
            }
        }
        if (kept.Count > 0)
        {
            sb.Append('?');
            sb.AppendJoin('&', kept
                .OrderBy(k => k.Key, StringComparer.Ordinal).ThenBy(k => k.Value, StringComparer.Ordinal)
                .Select(k => Uri.EscapeDataString(k.Key) + (k.Value.Length > 0 ? "=" + Uri.EscapeDataString(k.Value) : "")));
        }
        var result = sb.ToString();
        return result.Length > 800 ? result[..800] : result;
    }

    /// <summary>Returns the trimmed, cleaned URL suitable for storing and linking (tracking parameters and fragment removed).</summary>
    public static string Clean(string input)
    {
        if (!TryValidatePublicUrl(input, out var uri, out var error)) throw new AppValidationException("url", error);
        var builder = new UriBuilder(uri!) { Fragment = "" };
        builder.Host = builder.Host.ToLowerInvariant();
        var query = uri!.Query.TrimStart('?');
        if (query.Length > 0)
        {
            var kept = query.Split('&', StringSplitOptions.RemoveEmptyEntries).Where(p =>
            {
                var key = Uri.UnescapeDataString((p.Split('=')[0]).Replace('+', ' '));
                return !key.StartsWith("utm_", StringComparison.OrdinalIgnoreCase) && !TrackingParams.Contains(key);
            });
            builder.Query = string.Join('&', kept);
        }
        var s = builder.Uri.AbsoluteUri;
        return s;
    }

    public static string HostOf(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var u) ? u.Host.ToLowerInvariant().Replace("www.", "") : "";
}
