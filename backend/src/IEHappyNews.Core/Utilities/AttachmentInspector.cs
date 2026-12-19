using System.IO.Compression;
using System.Text;

namespace IEHappyNews.Core.Utilities;

public sealed record AttachmentInfo(string Format, string ContentType, string Extension, int Width, int Height)
{
    public bool IsImage => ContentType.StartsWith("image/", StringComparison.Ordinal);
}

/// <summary>
/// Decides what a reader's attachment really is from its bytes, never from the declared content type.
/// Accepts photos (JPEG, PNG, WEBP) and manuscripts (PDF, Word .docx without macros, plain text).
/// </summary>
public static class AttachmentInspector
{
    public static AttachmentInfo? Inspect(byte[] data, string? fileName)
    {
        if (ImageInspector.Inspect(data) is { } image)
            return new AttachmentInfo(image.Format, image.ContentType, image.Extension, image.Width, image.Height);
        if (data.AsSpan().StartsWith("%PDF-"u8)) return new AttachmentInfo("PDF", "application/pdf", ".pdf", 0, 0);
        // The registered .docx type is longer than the ContentType column. The file is only ever downloaded, by its .docx name.
        if (data.AsSpan().StartsWith("PK"u8)) return IsWordDocument(data) ? new AttachmentInfo("Word", "application/msword", ".docx", 0, 0) : null;
        if (string.Equals(Path.GetExtension(fileName), ".txt", StringComparison.OrdinalIgnoreCase) && IsPlainText(data))
            return new AttachmentInfo("Text", "text/plain", ".txt", 0, 0);
        return null;
    }

    private static bool IsWordDocument(byte[] data)
    {
        try
        {
            // Only the list of entries is read; nothing is unpacked.
            using var zip = new ZipArchive(new MemoryStream(data, writable: false), ZipArchiveMode.Read);
            return zip.GetEntry("[Content_Types].xml") != null && zip.GetEntry("word/document.xml") != null
                && !zip.Entries.Any(e => e.Name.StartsWith("vba", StringComparison.OrdinalIgnoreCase));
        }
        catch (InvalidDataException) { return false; }
    }

    private static bool IsPlainText(byte[] data)
    {
        // Notepad's "Unicode" files are UTF-16 with a byte-order mark; anything else is read as a single-byte superset of ASCII.
        var utf16 = data.Length >= 2 && ((data[0] == 0xFF && data[1] == 0xFE) || (data[0] == 0xFE && data[1] == 0xFF));
        var text = utf16 ? (data[0] == 0xFF ? Encoding.Unicode : Encoding.BigEndianUnicode).GetString(data) : Encoding.Latin1.GetString(data);
        return !text.Any(c => c < ' ' && c is not ('\t' or '\r' or '\n' or '\f'));
    }
}
