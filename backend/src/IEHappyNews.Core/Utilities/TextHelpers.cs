using System.Text;
using System.Text.RegularExpressions;

namespace IEHappyNews.Core.Utilities;

public static partial class TextHelpers
{
    public static string Slugify(string value)
    {
        // Fold accents (café → cafe) before stripping everything that is not a-z / 0-9.
        var decomposed = value.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var folded = new StringBuilder(decomposed.Length);
        foreach (var ch in decomposed)
            if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(ch) != System.Globalization.UnicodeCategory.NonSpacingMark) folded.Append(ch);
        var s = folded.ToString().Normalize(NormalizationForm.FormC);
        s = NonSlugChars().Replace(s, "-");
        s = s.Trim('-');
        return s.Length > 80 ? s[..80].Trim('-') : s;
    }

    /// <summary>Trims and collapses whitespace; strips control characters. Returns null for empty input.</summary>
    public static string? CleanText(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var sb = new StringBuilder(value.Length);
        foreach (var c in value.Trim())
        {
            if (char.IsControl(c) && c != '\n' && c != '\r' && c != '\t') continue;
            sb.Append(c);
        }
        var s = sb.ToString();
        return s.Length > maxLength ? s[..maxLength] : s;
    }

    public static string CleanRequired(string? value, int maxLength, string field, string label)
    {
        var s = CleanText(value, maxLength);
        if (s is null) throw new AppValidationException(field, $"{label} is required.");
        return s;
    }

    public static bool IsHexColor(string? value) => value is not null && HexColor().IsMatch(value);

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NonSlugChars();

    [GeneratedRegex("^#[0-9A-Fa-f]{6}$")]
    private static partial Regex HexColor();
}
