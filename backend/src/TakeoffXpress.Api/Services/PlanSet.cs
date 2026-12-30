using System.Drawing;
using System.Text.RegularExpressions;
using PDFtoImage;
using SkiaSharp;

#pragma warning disable CA1416 // PDFtoImage runs on Windows, Linux and macOS, which is everywhere this does.

namespace TakeoffXpress.Api.Services;

public record PlanDocument(string Name, byte[] Content);
/// <summary>One picture for the programs, with the words that introduce it.</summary>
public record PlanImage(string Label, byte[] Jpeg);
/// <summary>An electrical sheet: which page of which file, and its size in points.</summary>
public record SheetInfo(int Number, int File, int Page, string Name, double Width, double Height)
{
    public const int Sections = 12;
    /// <summary>The section's place on the sheet, as parts of its width and height. Sections are numbered on from sheet to sheet.</summary>
    public static (int Sheet, RectangleF Area) Section(IReadOnlyList<SheetInfo> sheets, int section)
    {
        var sheet = sheets[(section - 1) / Sections];
        var (columns, rows) = sheet.Width >= sheet.Height ? (4, 3) : (3, 4);
        var (row, column) = Math.DivRem((section - 1) % Sections, columns);
        return (sheet.Number, new RectangleF((float)column / columns, (float)row / rows, 1f / columns, 1f / rows));
    }
}

/// <summary>The electrical sheets of a job, whole and cut into enlarged, numbered sections.</summary>
public partial class PlanSet
{
    /// <summary>More sheets than this do not fit in one question to the programs.</summary>
    public const int MostSheets = 6;
    private const int Longest = 1600, SheetPixels = 5200;
    /// <summary>How much plan shows outside the border on each side, as a part of the section.</summary>
    private const float Margin = 0.12f;

    public required IReadOnlyList<SheetInfo> Sheets { get; init; }
    public required IReadOnlyList<PlanImage> Images { get; init; }
    public int SectionCount => Sheets.Count * SheetInfo.Sections;

    [GeneratedRegex(@"\bE-?\d{1,3}(\.\d+)?\b|\belectrical\s+(plan|layout|legend|floor|symbol)|\b(lighting|power|low[\s-]voltage)\s+(plan|layout)", RegexOptions.IgnoreCase)] private static partial Regex Electrical();

    public static PlanSet Open(IReadOnlyList<PlanDocument> plans)
    {
        try
        {
            var sheets = Find(plans);
            return new PlanSet { Sheets = sheets, Images = sheets.SelectMany(s => Cut(s, plans[s.File].Content)).ToList() };
        }
        catch (PDFtoImage.Exceptions.PdfException e)
        {
            throw new CountException($"The plans could not be opened ({(e is PDFtoImage.Exceptions.PdfPasswordProtectedException ? "a file has a password" : "a file is damaged or is not a real PDF")}).");
        }
    }

    /// <summary>The sheets that say they are electrical. When none does, as on a scanned plan, all of them.</summary>
    private static List<SheetInfo> Find(IReadOnlyList<PlanDocument> plans)
    {
        var all = new List<(SheetInfo Sheet, bool Electrical)>();
        for (var file = 0; file < plans.Count; file++)
        {
            var sizes = Conversion.GetPageSizes(plans[file].Content);
            var texts = Texts(plans[file].Content);
            for (var page = 0; page < sizes.Count; page++)
                all.Add((new SheetInfo(0, file, page, Text.Cut($"{plans[file].Name}, page {page + 1}", 300)!, sizes[page].Width, sizes[page].Height), page < texts.Count && Electrical().IsMatch(texts[page])));
        }
        var chosen = all.Any(s => s.Electrical) ? all.Where(s => s.Electrical).ToList() : all;
        if (chosen.Count == 0) throw new CountException("The plans have no pages.");
        if (chosen.Count > MostSheets)
            throw new CountException(chosen.Count < all.Count || all.All(s => s.Electrical) ? $"There are {chosen.Count} electrical sheets, and at most {MostSheets} can be counted together. Split them into more than one job."
                : $"None of the {all.Count} pages says it is electrical, and at most {MostSheets} can be counted together. Upload only the electrical sheets.");
        return chosen.Select((s, i) => s.Sheet with { Number = i + 1 }).ToList();
    }

    private static List<string> Texts(byte[] pdf)
    {
        try
        {
            using var doc = UglyToad.PdfPig.PdfDocument.Open(pdf);
            return doc.GetPages().Select(p => string.Join(' ', p.GetWords().Select(w => w.Text))).ToList();
        }
        catch (Exception) { return []; } // drawings that this reader cannot follow still open as pictures
    }

    private static SKBitmap Render(SheetInfo sheet, byte[] pdf, int longest)
    {
        var wide = sheet.Width >= sheet.Height;
        return Conversion.ToImage(pdf, sheet.Page, options: new RenderOptions { Width = wide ? longest : null, Height = wide ? null : longest, WithAspectRatio = true, WithAnnotations = true, BackgroundColor = SKColors.White });
    }

    public static byte[] Picture(SheetInfo sheet, byte[] pdf, int longest = 3200)
    {
        using var bitmap = Render(sheet, pdf, longest);
        return Jpeg(bitmap);
    }

    private static byte[] Jpeg(SKBitmap bitmap)
    {
        using var data = bitmap.Encode(SKEncodedImageFormat.Jpeg, 88);
        return data.ToArray();
    }

    private static IEnumerable<PlanImage> Cut(SheetInfo sheet, byte[] pdf)
    {
        yield return new($"Full sheet {sheet.Number}. Its sections are numbered {(sheet.Number - 1) * SheetInfo.Sections + 1} to {sheet.Number * SheetInfo.Sections}, from left to right and top to bottom:", Picture(sheet, pdf, 2000));
        using var whole = Render(sheet, pdf, SheetPixels);
        using var source = SKImage.FromBitmap(whole);
        for (var i = 1; i <= SheetInfo.Sections; i++)
        {
            var number = (sheet.Number - 1) * SheetInfo.Sections + i;
            var (_, area) = SheetInfo.Section([sheet with { Number = 1 }], i);
            var inside = new SKRect(area.Left * whole.Width, area.Top * whole.Height, area.Right * whole.Width, area.Bottom * whole.Height);
            var outside = SKRect.Inflate(inside, inside.Width * Margin, inside.Height * Margin);
            var scale = Longest / Math.Max(outside.Width, outside.Height);
            const int strip = 56; // the number goes above the plan, so it never covers a symbol
            using var picture = new SKBitmap(new SKImageInfo((int)(outside.Width * scale), (int)(outside.Height * scale) + strip, SKColorType.Rgba8888, SKAlphaType.Opaque));
            using (var canvas = new SKCanvas(picture))
            {
                canvas.Clear(SKColors.White);
                using var line = new SKPaint { Color = new SKColor(0, 90, 255), IsStroke = true, StrokeWidth = 4, IsAntialias = true };
                Number(canvas, number, line);
                canvas.Translate(0, strip);
                canvas.Scale(scale);
                canvas.Translate(-outside.Left, -outside.Top);
                canvas.ClipRect(outside); // or the sheet above would cover the number
                canvas.DrawImage(source, 0, 0, new SKSamplingOptions(SKCubicResampler.Mitchell));
                line.StrokeWidth = 3 / scale;
                canvas.DrawRect(inside, line);
            }
            yield return new($"Section {number} (sheet {sheet.Number}):", Jpeg(picture));
        }
    }

    /// <summary>Digits drawn as strokes, like on a clock: the server has no fonts.</summary>
    private static void Number(SKCanvas canvas, int number, SKPaint line)
    {
        //  a, b, c, d, e, f, g: the top, then clockwise, then the middle
        string[] strokes = ["abcdef", "bc", "abged", "abgcd", "fgbc", "afgcd", "afgedc", "abc", "abcdefg", "abcdfg"];
        const float w = 20, h = 20;
        float x = 16, y = 8;
        foreach (var digit in number.ToString(System.Globalization.CultureInfo.InvariantCulture))
        {
            foreach (var s in strokes[digit - '0'])
            {
                var (x1, y1, x2, y2) = s switch { 'a' => (0, 0, w, 0), 'b' => (w, 0, w, h), 'c' => (w, h, w, 2 * h), 'd' => (0, 2 * h, w, 2 * h), 'e' => (0, h, 0, 2 * h), 'f' => (0, 0, 0, h), _ => (0f, h, w, h) };
                canvas.DrawLine(x + x1, y + y1, x + x2, y + y2, line);
            }
            x += w + 14;
        }
    }
}
