using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using TakeoffXpress.Api.Data;

namespace TakeoffXpress.Api.Services;

/// <summary>One counted symbol: the section it is in, and where in it, in percent from the left and top of the border.</summary>
public record Symbol(int Section, double X, double Y, string Code);
/// <summary>One program's Part 1. Totals has every item, even those with 0.</summary>
public record CountResult(Dictionary<string, int> Totals, List<Symbol> Symbols, string? Notes, List<string> Mismatches);
public record PanelInfo(string Name, int Spaces, int SurgeSpaces);
/// <summary>What Part 2 says besides the lines of the two orders.</summary>
public record ListFacts(List<PanelInfo> Panels, string Scale, string SquareFeet, List<string> NotIncluded);
public record MaterialResult(List<MaterialLine> Lines, string? Notes, ListFacts Facts);

/// <summary>
/// Mike's takeoffXpress master command, version 3 (Dec 30, 2026). Its text is in MasterCommand.txt, word for word, and goes to the programs whole;
/// only the double braces are filled in. How to write the answer so that code can read and check it is a separate message.
/// </summary>
public static partial class MasterCommand
{
    private static readonly string Template = Load();

    private static string Load()
    {
        using var reader = new StreamReader(typeof(MasterCommand).Assembly.GetManifestResourceStream("MasterCommand.txt")!);
        return reader.ReadToEnd().ReplaceLineEndings("\n");
    }

    [GeneratedRegex(@"\{\{(\w+)\}\}")] private static partial Regex Blank();

    /// <summary>The command with its blanks filled in. The approved count stays blank for Part 1.</summary>
    public static string Fill(Job job, bool approved)
    {
        static string Day(DateOnly? d) => d?.ToString("MMMM d, yyyy", CultureInfo.InvariantCulture) ?? "";
        // In one pass, so nothing typed into a job detail is ever read as a blank.
        return Blank().Replace(Template, m => m.Groups[1].Value switch
        {
            "approved_count" => approved ? string.Join('\n', Catalog.Items.Select(d => $"{d.Name}: {ApprovedCount.Of(job, d.Code)}")) : "",
            "project_name" => OneLine(job.ProjectName), "job_address" => OneLine(job.JobAddress), "quote_date" => Day(job.QuoteDate), "rough_date" => Day(job.RoughDate), "trim_date" => Day(job.TrimDate),
            "device_style_and_color" => OneLine(job.DeviceStyle), "box_type" => OneLine(job.BoxType), "wiring_method" => OneLine(job.WiringMethod), "fixtures_by" => OneLine(job.FixturesBy),
            "service_size" => OneLine(job.ServiceSize), "service_type" => OneLine(job.ServiceType), "meter_location" => OneLine(job.MeterLocation), "panels" => OneLine(job.Panels), "panel_locations" => OneLine(job.PanelLocations),
            "utility_distance" => OneLine(job.UtilityDistance), "electric_or_gas" => OneLine(job.ElectricOrGas), "ac_units" => OneLine(job.AcUnits), "car_charger" => OneLine(job.CarCharger),
            var other => throw new InvalidOperationException($"The master command has a blank nobody fills in: {other}")
        });
    }

    public const string CountQuestion = """
        APPROVED COUNT is blank, so do PART 1 only. The full sheet and its enlarged, numbered sections are above. Each section has a blue border, and its number is above the plan.

        Give the results in these fields:
        - stopped: "" normally. If you have to stop because the symbols cannot be read, say why here and leave the lists empty.
        - device_count: the DEVICE COUNT table, every device name once.
        - total_devices: TOTAL DEVICES.
        - boxes_and_wired_locations: the BOXES AND WIRED LOCATIONS table, every name once.
        - checker_notes: the CHECKER NOTES, most important first. No questions.
        - not_on_the_plan: the items of the NOT ON THE PLAN line, names only.
        - symbol_list: the SYMBOL LIST. The position in the section is x and y, the center of the symbol in percent of the area inside the blue border: x from 0 at its left edge to 100 at its right edge, y from 0 at its top edge to 100 at its bottom edge.
        """;

    private static object Obj(object properties, params string[] required) => new { type = "object", properties, required, additionalProperties = false };
    private static object List(object items) => new { type = "array", items };
    private static object OneOf(IEnumerable<string> values) => new { type = "string", @enum = values.ToArray() };
    private static readonly object Str = new { type = "string" }, Int = new { type = "integer" }, Num = new { type = "number" }, Bool = new { type = "boolean" };

    /// <summary>The answer formats are in the subset of JSON Schema that all three services accept.</summary>
    public static object CountSchema()
    {
        static object Table(Device[] items) => List(Obj(new { item = OneOf(items.Select(d => d.Name)), count = Int }, "item", "count"));
        return Obj(new
            {
                stopped = Str, device_count = Table(Catalog.Counted), total_devices = Int, boxes_and_wired_locations = Table(Catalog.Boxes), checker_notes = List(Str), not_on_the_plan = List(Str),
                symbol_list = List(Obj(new { section = Int, x = Num, y = Num, item = OneOf(Catalog.Counted.Select(d => d.Name)) }, "section", "x", "y", "item"))
            }, "stopped", "device_count", "total_devices", "boxes_and_wired_locations", "checker_notes", "not_on_the_plan", "symbol_list");
    }

    public static CountResult ParseCount(string json, int sections) => Read(json, root =>
    {
        var symbols = root.GetProperty("symbol_list").EnumerateArray().Select(s => new Symbol(s.GetProperty("section").GetInt32(), s.GetProperty("x").GetDouble(), s.GetProperty("y").GetDouble(), Catalog.CodeOf(s.GetProperty("item").GetString()) ?? "")).ToList();
        if (OneLine(root.GetProperty("stopped").GetString()) is { Length: > 0 } stopped && symbols.Count == 0) throw new CountException($"It stopped without counting: {Text.Cut(stopped, 300)}");
        if (symbols.Any(s => s.Code.Length == 0 || s.Section < 1 || s.Section > sections || s.X is < -20 or > 120 || s.Y is < -20 or > 120)) throw new CountException("The symbol list had an item or a place that makes no sense.");
        var totals = Catalog.Items.ToDictionary(d => d.Code, _ => 0);
        var seen = new HashSet<string>();
        foreach (var row in root.GetProperty("device_count").EnumerateArray().Concat(root.GetProperty("boxes_and_wired_locations").EnumerateArray()))
        {
            var count = row.GetProperty("count").GetInt32();
            if (Catalog.CodeOf(row.GetProperty("item").GetString()) is not { } code || !seen.Add(code) || count is < 0 or > 100_000) throw new CountException("The count had an item or a quantity that makes no sense.");
            totals[code] = count;
        }
        if (totals.Values.Sum() == 0) throw new CountException("The count came back empty.");
        return new CountResult(totals, symbols, Notes(root, ("Checker notes", "checker_notes"), ("Not on the plan", "not_on_the_plan")), CountCheck.Mismatches(totals, symbols, root.GetProperty("total_devices").GetInt32()));
    });

    private static string? Notes(JsonElement root, params (string Title, string Field)[] parts) => Text.Cut(string.Join('\n', parts
        .Select(p => (p.Title, Lines: Strings(root, p.Field).Take(p.Field == "checker_notes" ? 5 : 50).ToList())).Where(p => p.Lines.Count > 0).Select(p => $"{p.Title}:\n{string.Join('\n', p.Lines.Select(l => "- " + l))}")), 4000);
    private static List<string> Strings(JsonElement root, string field) => root.GetProperty(field).EnumerateArray().Select(x => OneLine(x.GetString())).Where(x => x.Length > 0).Distinct().ToList();

    /// <summary>The kinds of line in the two orders, which order each belongs in, and how people see them.</summary>
    public static readonly IReadOnlyDictionary<string, (string Name, MaterialList? List)> Categories = new Dictionary<string, (string, MaterialList?)>
    {
        ["gang_box"] = ("Boxes", MaterialList.Rough), ["weatherproof_box"] = ("Boxes", MaterialList.Rough), ["ceiling_box"] = ("Boxes", MaterialList.Rough), ["fan_box"] = ("Boxes", MaterialList.Rough),
        ["wall_box"] = ("Boxes", MaterialList.Rough), ["floor_box"] = ("Boxes", MaterialList.Rough), ["popup_unit"] = ("Boxes", MaterialList.Rough), ["ceiling_outlet_box"] = ("Boxes", MaterialList.Rough),
        ["exhaust_fan"] = ("Exhaust fans", MaterialList.Rough), ["service"] = ("Service and panels", MaterialList.Rough), ["wire"] = ("Wire", MaterialList.Rough), ["fitting"] = ("Staples and connectors", null),
        ["device"] = ("Devices and fixtures", MaterialList.Trim), ["plate"] = ("Plates and covers", MaterialList.Trim), ["cover"] = ("Plates and covers", MaterialList.Trim), ["breaker"] = ("Breakers", MaterialList.Trim), ["other"] = ("Other", null)
    };
    public static string CategoryName(string category) => Categories.TryGetValue(category, out var c) ? c.Name : "";

    public static string ListQuestion(IReadOnlyCollection<string> problems) => $"""
        APPROVED COUNT is filled in, so do PART 2 only. The full sheet and its enlarged, numbered sections are above.

        Give the results in these fields. The website prints the job details, the two tables, the blank package price and the final statement from them, so do not write those yourself.
        - lines: every line of ORDER 1 (list rough) and ORDER 2 (list trim), in the order a wholesaler would read them. In each line:
          - category: gang_box for the 1-gang and larger boxes of switches, receptacles and 240V receptacles; weatherproof_box; ceiling_box for the round ceiling boxes; fan_box for the fan-rated boxes; wall_box for the round wall boxes; floor_box; popup_unit; ceiling_outlet_box for ceiling receptacles; exhaust_fan; service for meter and main equipment, disconnects, panels, surge protection, grounding, conduit and fittings of the service; wire for all cable and wire, the feeders too; fitting for staples and wire connectors; device for each receptacle, switch, light, ceiling fan and alarm itself; plate for wall plates; cover for the in-use covers of weatherproof receptacles; breaker; other.
          - item: for a device or an exhaust fan, its exact name in the approved count. Otherwise "".
          - gang: the gang size of a gang_box or plate. Otherwise 0.
          - description: up to 150 characters, plain, with size, amperage, voltage and color.
          - note: "" normally, or a few words the supply house needs. Set estimate_only for wire, staples and connectors instead of writing ESTIMATE.
          - quantity and unit: what to order, in ea, ft, roll, box or similar.
          - feet: for wire, the estimated feet with the 15% included. Otherwise 0.
          - poles: for a breaker, the spaces one takes. Otherwise 0.
          - panel_counts: for a breaker, how many go in each panel, in the order of panels. Otherwise empty. The quantity must be their sum. The main breaker that comes with a panel is part of the panel, not a breaker line.
        - panels: each panel, with its name, its number of spaces, and the spaces its surge protector takes.
        - not_included: the NOT INCLUDED list.
        - assumptions: the ASSUMPTIONS lines, statements only. Include how you found the scale, the approximate square footage, and service wire supplied by the utility if that applies. The website adds that the service size must be confirmed with a load calculation, so leave that out.
        Never write a question, or VERIFY, CONFIRM or TO BE DETERMINED, in any field.
        {(problems.Count == 0 ? "" : $"\nYour last answer did not pass the checks. Correct this:\n{string.Join("\n", problems.Select(p => "- " + p))}")}
        """;

    /// <summary>The first assumption, always. Lists made before version 3 of the command do not have it: theirs are things to verify.</summary>
    public const string AsDrawn = "Based on the plans as drawn.";
    public const string LoadCalculation = "The service size must be confirmed with a load calculation.";

    [GeneratedRegex(@"\bverify\b|\bconfirm\b|\bto be (determined|confirmed)\b|\?", RegexOptions.IgnoreCase)] private static partial Regex Open();

    /// <summary>Questions and open points, which this command does not allow in the lists.</summary>
    public static List<string> OpenPoints(MaterialResult r) => r.Lines.SelectMany(l => new[] { l.Description, l.Note ?? "" }).Concat((r.Notes ?? "").Split('\n')).Concat(r.Facts.NotIncluded)
        .Where(t => t != LoadCalculation && Open().IsMatch(t)).Distinct().Select(t => $"Make the choice yourself and state it, without a question, VERIFY, CONFIRM or TO BE DETERMINED: {t}").ToList();

    private static string OneLine(string? s) => s is null ? "" : string.Join(' ', s.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    public static object ListSchema() => Obj(new
        {
            lines = List(Obj(new
            {
                list = OneOf(["rough", "trim"]), category = OneOf(Categories.Keys), item = OneOf(Catalog.Counted.Select(d => d.Name).Append("")), gang = Int, description = Str, quantity = Num, unit = Str,
                note = Str, estimate_only = Bool, feet = Num, poles = Int, panel_counts = List(Int)
            }, "list", "category", "item", "gang", "description", "quantity", "unit", "note", "estimate_only", "feet", "poles", "panel_counts")),
            panels = List(Obj(new { name = Str, spaces = Int, surge_spaces = Int }, "name", "spaces", "surge_spaces")),
            not_included = List(Str), assumptions = List(Str)
        }, "lines", "panels", "not_included", "assumptions");

    public static MaterialResult ParseList(string json) => Read(json, root =>
    {
        var lines = new List<MaterialLine>();
        foreach (var l in root.GetProperty("lines").EnumerateArray())
        {
            var quantity = Math.Round(l.GetProperty("quantity").GetDecimal(), 2);
            var feet = Math.Round(l.GetProperty("feet").GetDecimal(), 0);
            var category = l.GetProperty("category").GetString()!;
            var gang = l.GetProperty("gang").GetInt32();
            var poles = l.GetProperty("poles").GetInt32();
            var counts = l.GetProperty("panel_counts").EnumerateArray().Select(c => c.GetInt32()).ToList();
            if (quantity is < 0 or > 1_000_000 || feet is < 0 or > 1_000_000 || gang is < 0 or > 12 || poles is < 0 or > 4 || counts.Count > 12 || counts.Any(c => c is < 0 or > 200) || !Categories.ContainsKey(category)) throw new CountException("The lists had a quantity that makes no sense.");
            if (quantity == 0) continue;
            lines.Add(new MaterialLine
            {
                List = l.GetProperty("list").GetString() switch { "rough" => MaterialList.Rough, "trim" => MaterialList.Trim, _ => throw new CountException("The answer was not in the expected format.") },
                Sort = lines.Count, Category = category, DeviceCode = Catalog.CodeOf(l.GetProperty("item").GetString()) ?? "", Gang = gang, Description = Text.Cut(l.GetProperty("description").GetString(), 200) ?? "Undescribed item",
                Calculated = quantity, Unit = Text.Cut(l.GetProperty("unit").GetString(), 10) ?? "ea", Note = Text.Cut(l.GetProperty("note").GetString(), 300),
                EstimateOnly = l.GetProperty("estimate_only").GetBoolean(), Feet = category == "wire" && feet > 0 ? feet : null, Poles = category == "breaker" ? poles : 0, PanelCounts = category == "breaker" ? string.Join(',', counts) : ""
            });
        }
        if (lines.Count == 0) throw new CountException("The lists came back empty.");
        var panels = root.GetProperty("panels").EnumerateArray().Select(p => new PanelInfo(Text.Cut(p.GetProperty("name").GetString(), 80) ?? "Panel", p.GetProperty("spaces").GetInt32(), p.GetProperty("surge_spaces").GetInt32())).ToList();
        if (panels.Count > 12 || panels.Any(p => p.Spaces is < 0 or > 200 || p.SurgeSpaces is < 0 or > 10)) throw new CountException("The lists had a panel that makes no sense.");
        var assumptions = Strings(root, "assumptions").Select(a => a.StartsWith(AsDrawn, StringComparison.OrdinalIgnoreCase) ? a[AsDrawn.Length..].Trim() : a).Where(a => a.Length > 0).Prepend(AsDrawn).ToList();
        if (lines.Any(l => l.Category == "service")) assumptions.Add(LoadCalculation);
        return new MaterialResult(lines, Text.Cut(string.Join('\n', assumptions), 4000), new ListFacts(panels, "", "", Strings(root, "not_included")));
    });

    private static T Read<T>(string json, Func<JsonElement, T> read)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            return read(doc.RootElement);
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException or OverflowException)
        {
            throw new CountException("The answer was not in the expected format.");
        }
    }
}
