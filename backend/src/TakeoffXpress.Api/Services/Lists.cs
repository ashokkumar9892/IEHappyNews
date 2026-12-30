using System.Net;
using ClosedXML.Excel;
using TakeoffXpress.Api.Data;

namespace TakeoffXpress.Api.Services;

/// <summary>The two lists. Same quantities; only the supply house's has places for prices, and neither mentions our fee.</summary>
public static class Lists
{
    public const string ExcelType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    private const string Note = "Quantities are recommended estimates. Contractor to verify before ordering. Service size, breaker types and wire sizes must be confirmed by a licensed electrician.";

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
            var row = Heading(sheet, job, $"{name} material to price", "Item", "Quantity", "Unit", "Catalog number", "Unit price", "Line total", "Notes");
            Widths(sheet, 60, 11, 8, 18, 13, 14, 44);
            var first = row;
            foreach (var m in lines)
            {
                sheet.Cell(row, 1).Value = m.Description;
                sheet.Cell(row, 2).Value = m.Quantity;
                sheet.Cell(row, 3).Value = m.Unit;
                sheet.Cell(row, 6).FormulaA1 = $"IF(E{row}=\"\",\"\",B{row}*E{row})";
                sheet.Cell(row, 7).Value = Notes(m);
                row++;
            }
            sheet.Range(first, 1, row - 1, 7).Style.Alignment.SetWrapText().Alignment.SetVertical(XLAlignmentVerticalValues.Top);
            sheet.Cell(row, 5).Value = $"{name} subtotal";
            sheet.Cell(row, 6).FormulaA1 = $"SUM(F{first}:F{row - 1})";
            sheet.Row(row).Style.Font.Bold = true;
            sheet.Range(first, 5, row, 6).Style.NumberFormat.Format = "$#,##0.00";
            sheet.Range(first, 4, row - 1, 5).Style.Fill.BackgroundColor = XLColor.LightYellow;
            totals.Add((name, $"{name}!F{row}"));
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
        Tables(book, job);
        return Save(book);
    }

    public static byte[] ForContractor(Job job)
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
        Tables(book, job);
        CountSheets(book, job);
        return Save(book);
    }

    /// <summary>The breakers of each panel and the wire estimate, from the lines of the two orders, so they always say the same.</summary>
    private static void Tables(XLWorkbook book, Job job)
    {
        var facts = ListCheck.Facts(job);
        var breakers = Included(job).Where(m => m.Category == "breaker").ToList();
        if (facts?.Panels.Count > 0)
        {
            var sheet = book.AddWorksheet("Breakers by panel");
            var row = Heading(sheet, job, "Breakers by panel", ["Breaker", .. facts.Panels.Select(p => p.Name), "Total"]);
            Widths(sheet, [60, .. facts.Panels.Select(_ => 22d), 11]);
            foreach (var b in breakers) Row(b.Description + (b.Verify ? " (VERIFY)" : ""), ListCheck.PanelCounts(b), b.Quantity);
            var used = facts.Panels.Select((p, i) => ListCheck.SpacesUsed(breakers, p, i)).ToList();
            Row("Breakers", facts.Panels.Select((_, i) => breakers.Sum(b => ListCheck.PanelCounts(b).ElementAtOrDefault(i))).ToList(), breakers.Sum(b => b.Quantity), true);
            Row("Spaces used, with surge protection", used, used.Sum(), true);
            Row("Spaces available", facts.Panels.Select((p, i) => p.Spaces - used[i]).ToList(), facts.Panels.Sum(p => p.Spaces) - used.Sum(), true);

            void Row(string name, List<int> each, decimal total, bool bold = false)
            {
                sheet.Cell(row, 1).Value = name;
                sheet.Cell(row, 1).Style.Alignment.SetWrapText();
                for (var i = 0; i < each.Count && i < facts.Panels.Count; i++) sheet.Cell(row, i + 2).Value = each[i];
                sheet.Cell(row, facts.Panels.Count + 2).Value = total;
                sheet.Row(row++).Style.Font.Bold = bold;
            }
        }
        var wires = Included(job).Where(m => m.Category == "wire").ToList();
        if (wires.Count > 0)
        {
            var sheet = book.AddWorksheet("Wire estimate");
            var row = Heading(sheet, job, "Wire estimate", "Wire type", "Estimated feet", "Order quantity");
            Widths(sheet, 60, 16, 18);
            foreach (var w in wires)
            {
                sheet.Cell(row, 1).Value = w.Description + (w.Verify ? " (VERIFY)" : "");
                sheet.Cell(row, 1).Style.Alignment.SetWrapText();
                if (w.Feet is { } feet) sheet.Cell(row, 2).Value = feet;
                sheet.Cell(row++, 3).Value = $"{w.Quantity:0.##} {w.Unit}";
            }
            row++;
            foreach (var note in new[] { "Estimate only. 15% is included.", facts?.Scale is { Length: > 0 } s ? $"Scale: {s}" : null, facts?.SquareFeet is { Length: > 0 } f ? $"Approximate square footage: {f}" : null }.OfType<string>())
            {
                sheet.Cell(row, 1).Value = note;
                sheet.Cell(row++, 1).Style.Alignment.SetWrapText();
            }
        }
    }

    /// <summary>The count on its own, as it is now.</summary>
    public static byte[] ForCount(Job job)
    {
        using var book = new XLWorkbook();
        CountSheets(book, job);
        return Save(book);
    }

    private static void CountSheets(XLWorkbook book, Job job)
    {
        var totals = book.AddWorksheet("Device count");
        var row = Heading(totals, job, "Device count, whole house", "Item", "Count");
        Widths(totals, 60, 14);
        if (ApprovedCount.IsEarlier(job))
        {
            foreach (var (name, total, _) in ApprovedCount.Earlier(job.Lines, l => ((ReviewLine)l).Quantity ?? 0).Where(i => i.Total > 0)) Pair(name, total);
            return;
        }
        int? Number(Device d) => job.Lines.FirstOrDefault(l => l.DeviceCode == d.Code)?.Quantity;
        foreach (var d in Catalog.Counted) Pair(d.Name, Number(d));
        // A partial total would look like the real one.
        Pair("Total devices", Catalog.Counted.All(d => Number(d) is not null) ? Catalog.Counted.Sum(d => Number(d)) : null, true);
        row++;
        Pair("Boxes and wired locations", null, true);
        foreach (var d in Catalog.Boxes) Pair(d.Name, Number(d));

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
        if (ListCheck.Facts(job)?.NotIncluded is { Count: > 0 } left)
        {
            sheet.Cell(++row, 1).Value = "Not included";
            sheet.Cell(row++, 1).Style.Font.SetBold();
            foreach (var item in left)
            {
                sheet.Cell(row, 1).Value = item;
                sheet.Cell(row++, 1).Style.Alignment.SetWrapText();
            }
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
    public static Mail SupplyHouseMail(Job job)
    {
        var passOn = job.ContractorEmail is null;
        List<MailAttachment> files = [new(FileName(job, true), ExcelType, ForSupplyHouse(job))];
        if (passOn) files.Add(new(FileName(job, false), ExcelType, ForContractor(job)));
        var intro = $"The checked rough and trim material lists for {job.ProjectName}{(job.ContractorName is null ? "" : $" ({job.ContractorName})")} are attached, ready to price as two orders on one quote." +
                    (passOn ? " The second file is the contractor's copy, with quantities only: please pass it on with your quote." : " We sent the contractor a copy with quantities only.");
        return Compose(job, job.SupplyHouse!.Email, "Material lists to price", intro, files);
    }

    public static Mail ContractorMail(Job job) =>
        Compose(job, job.ContractorEmail!, "Your material lists", $"Here are the rough and trim material lists for {job.ProjectName}, counted from your plans and checked by an estimator. {job.SupplyHouse!.Name} will quote both orders together.",
            [new(FileName(job, false), ExcelType, ForContractor(job))]);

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
