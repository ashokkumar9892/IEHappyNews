using System.Net;
using ClosedXML.Excel;
using TakeoffXpress.Api.Data;

namespace TakeoffXpress.Api.Services;

/// <summary>The two lists. Same quantities; only the supply house's has places for prices, and neither mentions our fee.</summary>
public static class Lists
{
    public const string ExcelType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    private const string Note = "Quantities are estimated from the plans. Check them against the job before ordering.";

    public static List<MaterialLine> Included(Job job) => job.Materials.Where(m => m.Quantity > 0).OrderBy(m => m.MaterialId ?? int.MaxValue).ThenBy(m => m.Description, StringComparer.OrdinalIgnoreCase).ToList();

    public static byte[] ForSupplyHouse(Job job)
    {
        using var book = new XLWorkbook();
        var sheet = book.AddWorksheet("Price this list");
        var row = Heading(sheet, job, "Material list to price", "Material", "Unit", "Quantity", "Unit price", "Total");
        var first = row;
        foreach (var m in Included(job))
        {
            Material(sheet, row, m);
            sheet.Cell(row, 5).FormulaA1 = $"IF(D{row}=\"\",\"\",C{row}*D{row})";
            row++;
        }
        sheet.Cell(row, 4).Value = "Package total";
        sheet.Cell(row, 5).FormulaA1 = $"SUM(E{first}:E{row - 1})";
        sheet.Row(row).Style.Font.Bold = true;
        sheet.Range(first, 4, row, 5).Style.NumberFormat.Format = "$#,##0.00";
        sheet.Range(first, 4, row - 1, 4).Style.Fill.BackgroundColor = XLColor.LightYellow;
        return Save(book);
    }

    public static byte[] ForContractor(Job job, IReadOnlyDictionary<string, Device> devices)
    {
        using var book = new XLWorkbook();
        var sheet = book.AddWorksheet("Materials");
        var row = Heading(sheet, job, "Material list", "Material", "Unit", "Quantity");
        foreach (var m in Included(job)) Material(sheet, row++, m);

        var rooms = book.AddWorksheet("Count by room");
        row = Heading(rooms, job, "Count by room", "Room", "Device", "Quantity");
        foreach (var l in job.Lines.Where(l => l.Quantity > 0).OrderBy(l => l.Room, StringComparer.OrdinalIgnoreCase).ThenBy(l => devices[l.DeviceCode].Sort))
        {
            rooms.Cell(row, 1).Value = l.Room;
            rooms.Cell(row, 2).Value = l.Description.Length > 0 ? l.Description : devices[l.DeviceCode].Name;
            rooms.Cell(row++, 3).Value = l.Quantity!.Value;
        }
        rooms.Column(2).Width = 34;
        return Save(book);
    }

    public static string FileName(Job job, bool supplyHouse) =>
        $"{job.Reference}{(job.Revision > 1 ? $"-rev{job.Revision}" : "")}-{(supplyHouse ? "to-price" : "materials")}.xlsx";

    /// <summary>For the supply house. The contractor's list goes with it when we have no address for the contractor.</summary>
    public static Mail SupplyHouseMail(Job job, IReadOnlyDictionary<string, Device> devices)
    {
        var passOn = job.ContractorEmail is null;
        List<MailAttachment> files = [new(FileName(job, true), ExcelType, ForSupplyHouse(job))];
        if (passOn) files.Add(new(FileName(job, false), ExcelType, ForContractor(job, devices)));
        var intro = $"The checked material list for {job.ProjectName}{(job.ContractorName is null ? "" : $" ({job.ContractorName})")} is attached, ready to price as one delivered package." +
                    (passOn ? " The second file is the contractor's copy, with quantities only: please pass it on with your quote." : " We sent the contractor a copy with quantities only.");
        return Compose(job, job.SupplyHouse!.Email, "Material list to price", intro, files);
    }

    public static Mail ContractorMail(Job job, IReadOnlyDictionary<string, Device> devices) =>
        Compose(job, job.ContractorEmail!, "Your material list", $"Here is the material list for {job.ProjectName}, counted from your plans and checked by an estimator. {job.SupplyHouse!.Name} will quote you one price for the package.",
            [new(FileName(job, false), ExcelType, ForContractor(job, devices))]);

    private static Mail Compose(Job job, string to, string title, string intro, List<MailAttachment> files)
    {
        static string E(string s) => WebUtility.HtmlEncode(s);
        if (job.Revision > 1) (title, intro) = ("REVISED: " + title, "This replaces the list we sent before. " + intro);
        var lines = Included(job);
        var text = $"{intro}\n\n{string.Join("\n", lines.Select(m => $"{m.Quantity:0.##} {m.Unit}  {m.Description}"))}\n\n{Note}\nReference {job.Reference}\n";
        var rows = string.Concat(lines.Select(m => $"<tr><td style=\"padding:6px 12px 6px 0;text-align:right;white-space:nowrap\">{m.Quantity:#,0.##} {E(m.Unit)}</td><td style=\"padding:6px 0\">{E(m.Description)}</td></tr>"));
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
        for (var i = 0; i < columns.Length; i++) sheet.Cell(5, i + 1).Value = columns[i];
        sheet.Range(5, 1, 5, columns.Length).Style.Font.SetBold().Border.SetBottomBorder(XLBorderStyleValues.Thin);
        // Fixed widths: fitting them to the text needs fonts, which the server does not have.
        sheet.Column(1).Width = 52;
        for (var i = 2; i <= columns.Length; i++) sheet.Column(i).Width = 14;
        sheet.SheetView.FreezeRows(5);
        sheet.PageSetup.FitToPages(1, 0);
        return 6;
    }

    private static void Material(IXLWorksheet sheet, int row, MaterialLine m)
    {
        sheet.Cell(row, 1).Value = m.Description;
        sheet.Cell(row, 2).Value = m.Unit;
        sheet.Cell(row, 3).Value = m.Quantity;
    }

    private static byte[] Save(XLWorkbook book)
    {
        using var stream = new MemoryStream();
        book.SaveAs(stream);
        return stream.ToArray();
    }
}
