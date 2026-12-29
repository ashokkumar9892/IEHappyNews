using System.Net;
using ClosedXML.Excel;
using TakeoffXpress.Api.Data;

namespace TakeoffXpress.Api.Services;

/// <summary>The two lists. Same quantities; only the supply house's has places for prices, and neither mentions our fee.</summary>
public static class Lists
{
    public const string ExcelType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    private const string Note = "Quantities are recommended estimates. Contractor to verify before ordering.";

    public static IOrderedEnumerable<MaterialLine> Ordered(IEnumerable<MaterialLine> lines) =>
        lines.OrderBy(m => m.List is null ? 2 : (int)m.List).ThenBy(m => m.Sort).ThenBy(m => m.MaterialId ?? int.MaxValue).ThenBy(m => m.Description, StringComparer.OrdinalIgnoreCase);

    public static List<MaterialLine> Included(Job job) => Ordered(job.Materials.Where(m => m.Quantity > 0)).ToList();

    /// <summary>The orders in the job. Lists made before rough and trim were separate have one, without a name.</summary>
    private static List<(string Name, List<MaterialLine> Lines)> Orders(Job job) =>
        Included(job).GroupBy(m => m.List).Select(g => (g.Key switch { MaterialList.Rough => "Rough", MaterialList.Trim => "Trim", _ => "Material" }, g.ToList())).ToList();

    private static string Notes(MaterialLine m) => string.Join(". ", new[] { m.Verify ? "VERIFY" : null, m.EstimateOnly ? "ESTIMATE ONLY" : null, m.Note }.Where(n => !string.IsNullOrEmpty(n)));

    /// <summary>Both orders of the quote, each on its own sheet, and one summary with the total of both.</summary>
    public static byte[] ForSupplyHouse(Job job)
    {
        using var book = new XLWorkbook();
        var summary = book.AddWorksheet("Quote summary");
        var totals = new List<(string Name, string Cell)>();
        foreach (var (name, lines) in Orders(job))
        {
            var sheet = book.AddWorksheet(name);
            var row = Heading(sheet, job, $"{name} material to price", "Line", "Category", "Description", "Quantity", "Unit", "Notes", "Catalog number", "Unit price", "Line total");
            Widths(sheet, 7, 24, 52, 11, 8, 40, 18, 13, 14);
            var first = row;
            foreach (var m in lines)
            {
                sheet.Cell(row, 1).Value = row - first + 1;
                sheet.Cell(row, 2).Value = MasterCommand.Categories.GetValueOrDefault(m.Category, "");
                sheet.Cell(row, 3).Value = m.Description;
                sheet.Cell(row, 4).Value = m.Quantity;
                sheet.Cell(row, 5).Value = m.Unit;
                sheet.Cell(row, 6).Value = Notes(m);
                sheet.Cell(row, 9).FormulaA1 = $"IF(H{row}=\"\",\"\",D{row}*H{row})";
                row++;
            }
            sheet.Range(first, 3, row - 1, 6).Style.Alignment.SetWrapText().Alignment.SetVertical(XLAlignmentVerticalValues.Top);
            sheet.Cell(row, 8).Value = $"{name} subtotal";
            sheet.Cell(row, 9).FormulaA1 = $"SUM(I{first}:I{row - 1})";
            sheet.Row(row).Style.Font.Bold = true;
            sheet.Range(first, 8, row, 9).Style.NumberFormat.Format = "$#,##0.00";
            sheet.Range(first, 7, row - 1, 8).Style.Fill.BackgroundColor = XLColor.LightYellow;
            totals.Add((name, $"{name}!I{row}"));
        }

        var line = Heading(summary, job, "Quote summary", "Order", "Subtotal");
        Widths(summary, 60, 26);
        var top = line;
        foreach (var (name, cell) in totals)
        {
            summary.Cell(line, 1).Value = name;
            summary.Cell(line++, 2).FormulaA1 = cell;
        }
        summary.Cell(line, 1).Value = "Total for both orders";
        summary.Cell(line, 2).FormulaA1 = $"SUM(B{top}:B{line - 1})";
        summary.Row(line).Style.Font.Bold = true;
        summary.Range(top, 2, line, 2).Style.NumberFormat.Format = "$#,##0.00";
        Facts(summary, line + 2, job);
        return Save(book);
    }

    public static byte[] ForContractor(Job job, IReadOnlyDictionary<string, Device> devices)
    {
        using var book = new XLWorkbook();
        foreach (var (name, lines) in Orders(job))
        {
            var sheet = book.AddWorksheet(name);
            var row = Heading(sheet, job, $"{name} material", "Description", "Unit", "Quantity", "Notes");
            Widths(sheet, 52, 8, 11, 50);
            foreach (var m in lines)
            {
                sheet.Cell(row, 1).Value = m.Description;
                sheet.Cell(row, 2).Value = m.Unit;
                sheet.Cell(row, 3).Value = m.Quantity;
                sheet.Cell(row, 4).Value = Notes(m);
                sheet.Row(row++).Style.Alignment.SetWrapText().Alignment.SetVertical(XLAlignmentVerticalValues.Top);
            }
        }
        var facts = book.AddWorksheet("Check before ordering");
        Widths(facts, 60, 26);
        Facts(facts, Heading(facts, job, "Check before ordering"), job);
        CountSheets(book, job, devices);
        return Save(book);
    }

    /// <summary>The count on its own, as it is now.</summary>
    public static byte[] ForCount(Job job, IReadOnlyDictionary<string, Device> devices)
    {
        using var book = new XLWorkbook();
        CountSheets(book, job, devices);
        return Save(book);
    }

    private static void CountSheets(XLWorkbook book, Job job, IReadOnlyDictionary<string, Device> devices)
    {
        var totals = book.AddWorksheet("Device count");
        var row = Heading(totals, job, "Device count", "Device or fixture", "Total");
        Widths(totals, 52, 14);
        var all = ApprovedCount.Devices(job);
        foreach (var d in all) Pair(Opening.Name(d.Code, d.Description, devices), d.Total);
        Pair("Total devices", all.Sum(d => d.Total), true);
        row++;
        Pair("Box size", null, true);
        var boxes = ApprovedCount.Boxes(job);
        foreach (var (gang, number) in boxes) Pair($"{gang}-gang box", number);
        Pair("Total gang boxes", boxes.Values.Sum(), true);
        Pair("Total openings", ApprovedCount.Setups(job).Sum(s => s.Openings), true);

        var rooms = book.AddWorksheet("Count by room");
        row = Heading(rooms, job, "Count by room", "Room", "Sheet", "Gang size", "What is in it", "Openings");
        Widths(rooms, 36, 10, 11, 60, 11);
        foreach (var l in job.Lines.Where(l => l.Quantity > 0).OrderBy(l => l.Room, StringComparer.OrdinalIgnoreCase).ThenByDescending(l => l.Gang).ThenBy(l => devices[l.DeviceCode].Sort))
        {
            rooms.Cell(row, 1).Value = l.Room;
            rooms.Cell(row, 2).Value = l.Sheet ?? "";
            if (l.Gang > 0) rooms.Cell(row, 3).Value = l.Gang;
            rooms.Cell(row, 4).Value = Opening.Contents(l, devices);
            rooms.Cell(row++, 5).Value = l.Quantity!.Value;
        }

        void Pair(string name, int? number, bool bold = false)
        {
            totals.Cell(row, 1).Value = name;
            if (number is { } n) totals.Cell(row, 2).Value = n;
            totals.Row(row++).Style.Font.Bold = bold;
        }
    }

    /// <summary>Where and when, and what must be confirmed.</summary>
    private static void Facts(IXLWorksheet sheet, int row, Job job)
    {
        foreach (var (name, value) in new[] { ("Delivery address", job.JobAddress), ("Quote needed by", Day(job.QuoteDate)), ("Rough delivery date", Day(job.RoughDate)), ("Trim delivery date", Day(job.TrimDate)) })
        {
            sheet.Cell(row, 1).Value = name;
            sheet.Cell(row, 2).Value = value ?? "To be confirmed";
            sheet.Cell(row++, 2).Style.Alignment.SetWrapText();
        }
        if (job.ListNotes is null) return;
        sheet.Cell(++row, 1).Value = "Confirm before ordering";
        sheet.Cell(row++, 1).Style.Font.SetBold();
        foreach (var note in job.ListNotes.Split('\n'))
        {
            sheet.Cell(row, 1).Value = note;
            sheet.Cell(row++, 1).Style.Alignment.SetWrapText();
        }
    }

    private static string? Day(DateOnly? d) => d?.ToString("MMM d, yyyy", System.Globalization.CultureInfo.InvariantCulture);

    public static string FileName(Job job, bool supplyHouse) =>
        $"{job.Reference}{(job.Revision > 1 ? $"-rev{job.Revision}" : "")}-{(supplyHouse ? "to-price" : "materials")}.xlsx";

    /// <summary>For the supply house. The contractor's list goes with it when we have no address for the contractor.</summary>
    public static Mail SupplyHouseMail(Job job, IReadOnlyDictionary<string, Device> devices)
    {
        var passOn = job.ContractorEmail is null;
        List<MailAttachment> files = [new(FileName(job, true), ExcelType, ForSupplyHouse(job))];
        if (passOn) files.Add(new(FileName(job, false), ExcelType, ForContractor(job, devices)));
        var intro = $"The checked rough and trim material lists for {job.ProjectName}{(job.ContractorName is null ? "" : $" ({job.ContractorName})")} are attached, ready to price as two orders on one quote." +
                    (passOn ? " The second file is the contractor's copy, with quantities only: please pass it on with your quote." : " We sent the contractor a copy with quantities only.");
        return Compose(job, job.SupplyHouse!.Email, "Material lists to price", intro, files);
    }

    public static Mail ContractorMail(Job job, IReadOnlyDictionary<string, Device> devices) =>
        Compose(job, job.ContractorEmail!, "Your material lists", $"Here are the rough and trim material lists for {job.ProjectName}, counted from your plans and checked by an estimator. {job.SupplyHouse!.Name} will quote both orders together.",
            [new(FileName(job, false), ExcelType, ForContractor(job, devices))]);

    private static Mail Compose(Job job, string to, string title, string intro, List<MailAttachment> files)
    {
        static string E(string s) => WebUtility.HtmlEncode(s);
        if (job.Revision > 1) (title, intro) = ("REVISED: " + title, "This replaces the lists we sent before. " + intro);
        var orders = Orders(job);
        var text = $"{intro}\n\n{string.Join("\n\n", orders.Select(o => $"{o.Name.ToUpperInvariant()}\n{string.Join("\n", o.Lines.Select(m => $"{m.Quantity:0.##} {m.Unit}  {m.Description}{(Notes(m) is { Length: > 0 } n ? $" ({n})" : "")}"))}"))}\n\n{Note}\nReference {job.Reference}\n";
        var rows = string.Concat(orders.Select(o => $"<tr><th colspan=\"2\" style=\"padding:16px 0 4px;text-align:left\">{E(o.Name)}</th></tr>" + string.Concat(o.Lines.Select(m =>
            $"<tr><td style=\"padding:6px 12px 6px 0;text-align:right;white-space:nowrap;vertical-align:top\">{m.Quantity:#,0.##} {E(m.Unit)}</td><td style=\"padding:6px 0\">{E(m.Description)}{(Notes(m) is { Length: > 0 } n ? $"<br><span style=\"color:#51606e;font-size:13px\">{E(n)}</span>" : "")}</td></tr>"))));
        var html = $"""
            <!doctype html><html><body style="font-family:Arial,sans-serif;color:#16232f;font-size:15px;line-height:1.5">
            <p>{E(intro)}</p><table style="border-collapse:collapse">{rows}</table>
            <p style="color:#51606e;font-size:13px">{E(Note)}<br>Reference {job.Reference}</p></body></html>
            """;
        return new Mail(to, $"{title}: {job.ProjectName} ({job.Reference})", text, html, [.. files]);
    }

    private static int Heading(IXLWorksheet sheet, Job job, string title, params string[] columns)
    {
        sheet.Cell(1, 1).Value = $"{title}: {job.ProjectName}{(job.Revision > 1 ? $" (revision {job.Revision})" : "")}";
        sheet.Cell(1, 1).Style.Font.SetBold().Font.SetFontSize(14);
        sheet.Cell(2, 1).Value = $"Reference {job.Reference}{(job.ContractorName is null ? "" : $", for {job.ContractorName}")}";
        sheet.Cell(3, 1).Value = Note;
        sheet.PageSetup.FitToPages(1, 0);
        if (columns.Length == 0) return 5;
        for (var i = 0; i < columns.Length; i++) sheet.Cell(5, i + 1).Value = columns[i];
        sheet.Range(5, 1, 5, columns.Length).Style.Font.SetBold().Border.SetBottomBorder(XLBorderStyleValues.Thin);
        sheet.SheetView.FreezeRows(5);
        return 6;
    }

    /// <summary>Fixed widths: fitting them to the text needs fonts, which the server does not have.</summary>
    private static void Widths(IXLWorksheet sheet, params double[] widths)
    {
        for (var i = 0; i < widths.Length; i++) sheet.Column(i + 1).Width = widths[i];
    }

    private static byte[] Save(XLWorkbook book)
    {
        using var stream = new MemoryStream();
        book.SaveAs(stream);
        return stream.ToArray();
    }
}
