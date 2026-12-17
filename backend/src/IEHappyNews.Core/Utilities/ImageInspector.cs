using System.Buffers.Binary;

namespace IEHappyNews.Core.Utilities;

public sealed record ImageInfo(string Format, string ContentType, string Extension, int Width, int Height);

/// <summary>
/// Validates uploaded images by inspecting their actual bytes (magic numbers and headers),
/// never trusting the file name or the client-declared content type.
/// Supports JPEG, PNG and WEBP.
/// </summary>
public static class ImageInspector
{
    public static ImageInfo? Inspect(ReadOnlySpan<byte> data)
    {
        if (data.Length < 32) return null;
        if (data[0] == 0x89 && data[1] == 0x50 && data[2] == 0x4E && data[3] == 0x47 && data[4] == 0x0D && data[5] == 0x0A && data[6] == 0x1A && data[7] == 0x0A)
            return InspectPng(data);
        if (data[0] == 0xFF && data[1] == 0xD8 && data[2] == 0xFF)
            return InspectJpeg(data);
        if (data[..4].SequenceEqual("RIFF"u8) && data.Slice(8, 4).SequenceEqual("WEBP"u8))
            return InspectWebp(data);
        return null;
    }

    private static ImageInfo? InspectPng(ReadOnlySpan<byte> d)
    {
        // IHDR must be the first chunk
        if (!d.Slice(12, 4).SequenceEqual("IHDR"u8)) return null;
        var w = BinaryPrimitives.ReadInt32BigEndian(d.Slice(16, 4));
        var h = BinaryPrimitives.ReadInt32BigEndian(d.Slice(20, 4));
        return Valid(w, h) ? new ImageInfo("PNG", "image/png", ".png", w, h) : null;
    }

    private static ImageInfo? InspectJpeg(ReadOnlySpan<byte> d)
    {
        var i = 2;
        while (i + 9 < d.Length)
        {
            if (d[i] != 0xFF) { i++; continue; }
            var marker = d[i + 1];
            if (marker == 0xD8 || marker == 0x01 || (marker >= 0xD0 && marker <= 0xD7)) { i += 2; continue; }
            if (marker == 0xFF) { i++; continue; }
            var len = BinaryPrimitives.ReadUInt16BigEndian(d.Slice(i + 2, 2));
            if (len < 2) return null;
            // SOF0..SOF15 except DHT(C4), JPG(C8), DAC(CC)
            if (marker >= 0xC0 && marker <= 0xCF && marker != 0xC4 && marker != 0xC8 && marker != 0xCC)
            {
                var h = BinaryPrimitives.ReadUInt16BigEndian(d.Slice(i + 5, 2));
                var w = BinaryPrimitives.ReadUInt16BigEndian(d.Slice(i + 7, 2));
                return Valid(w, h) ? new ImageInfo("JPEG", "image/jpeg", ".jpg", w, h) : null;
            }
            if (marker == 0xDA || marker == 0xD9) return null; // start of scan before frame header
            i += 2 + len;
        }
        return null;
    }

    private static ImageInfo? InspectWebp(ReadOnlySpan<byte> d)
    {
        var chunk = d.Slice(12, 4);
        int w, h;
        if (chunk.SequenceEqual("VP8 "u8))
        {
            if (d.Length < 30 || d[23] != 0x9D || d[24] != 0x01 || d[25] != 0x2A) return null;
            w = BinaryPrimitives.ReadUInt16LittleEndian(d.Slice(26, 2)) & 0x3FFF;
            h = BinaryPrimitives.ReadUInt16LittleEndian(d.Slice(28, 2)) & 0x3FFF;
        }
        else if (chunk.SequenceEqual("VP8L"u8))
        {
            if (d[20] != 0x2F) return null;
            var bits = BinaryPrimitives.ReadUInt32LittleEndian(d.Slice(21, 4));
            w = (int)(bits & 0x3FFF) + 1;
            h = (int)((bits >> 14) & 0x3FFF) + 1;
        }
        else if (chunk.SequenceEqual("VP8X"u8))
        {
            w = 1 + (d[24] | (d[25] << 8) | (d[26] << 16));
            h = 1 + (d[27] | (d[28] << 8) | (d[29] << 16));
        }
        else return null;
        return Valid(w, h) ? new ImageInfo("WEBP", "image/webp", ".webp", w, h) : null;
    }

    private static bool Valid(int w, int h) => w > 0 && h > 0 && w <= 10000 && h <= 10000;
}
