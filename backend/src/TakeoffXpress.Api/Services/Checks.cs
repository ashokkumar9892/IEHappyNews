using System.Text.Json;
using TakeoffXpress.Api.Data;

namespace TakeoffXpress.Api.Services;

/// <summary>Adding up is done by code, never by a program.</summary>
public static class CountCheck
{
    public const int Tries = 2;

    /// <summary>Where a program's symbol list and its totals differ.</summary>
    public static List<string> Mismatches(IReadOnlyDictionary<string, int> totals, IReadOnlyCollection<Symbol> symbols, int totalDevices)
    {
        var listed = symbols.CountBy(s => s.Code).ToDictionary();
        var wrong = Catalog.Counted.Where(d => listed.GetValueOrDefault(d.Code) != totals[d.Code]).Select(d => $"{d.Name}: total {totals[d.Code]}, symbol list {listed.GetValueOrDefault(d.Code)}").ToList();
        var sum = Catalog.Counted.Sum(d => totals[d.Code]);
        if (sum != totalDevices) wrong.Add($"Total devices: {totalDevices} given, the items add up to {sum}");
        return wrong;
    }

    /// <summary>A count whose list does not match its totals is run again. If the last try does not match either, the closest one is kept and says so.</summary>
    public static async Task<CountResult> UntilItAddsUpAsync(Func<Task<CountResult>> count, CancellationToken ct)
    {
        CountResult? best = null;
        for (var i = 0; i < Tries && best is not { Mismatches.Count: 0 }; i++)
        {
            try
            {
                var next = await count();
                if (best is null || next.Mismatches.Count < best.Mismatches.Count) best = next;
            }
            catch (Exception) when (best is not null && !ct.IsCancellationRequested) { break; }
        }
        return best!;
    }

    /// <summary>What does not fit together in a count: the switches and their boxes, and 3-way switches without a partner.</summary>
    public static List<string> Problems(IReadOnlyDictionary<string, int> n)
    {
        var problems = new List<string>();
        var switches = n["switch_1p"] + n["switch_3w"] + n["switch_4w"] + n["dimmer"];
        var room = n["box_1"] + 2 * n["box_2"] + 3 * n["box_3"] + 4 * n["box_4"] + 5 * n["box_5"];
        if (n["box_5"] > 0 ? switches < room : switches != room) problems.Add($"There are {switches} switches, but the switch boxes hold {room}{(n["box_5"] > 0 ? " or more" : "")}");
        if (n["switch_3w"] % 2 != 0) problems.Add($"3-way switches come in pairs, and {n["switch_3w"]} is an odd number");
        return problems;
    }
}

public static class ApprovedCount
{
    /// <summary>Counted room by room, before version 2 of the master command.</summary>
    public static bool IsEarlier(Job job) => job.Lines.Any(l => l.Room.Length > 0) || job.Runs.Any(r => r.Lines.Any(l => l.Room.Length > 0));

    public static int Of(Job job, string code) => job.Lines.FirstOrDefault(l => l.DeviceCode == code)?.Quantity ?? 0;
    public static Dictionary<string, int> All(Job job) => Catalog.Items.ToDictionary(d => d.Code, d => Of(job, d.Code));

    /// <summary>Whole-house totals of an earlier count, by name: devices, then boxes.</summary>
    public static List<(string Name, int Total, bool IsBox)> Earlier(IEnumerable<IOpening> lines, Func<IOpening, int> quantity)
    {
        var all = lines.ToList();
        return [.. all.SelectMany(l => Items(l).Select(i => (Name: i.Code == "other" && l.Description.Length > 0 ? l.Description : Catalog.Of(i.Code).Name, Total: i.Number * quantity(l)))).GroupBy(i => i.Name).Select(g => (g.Key, g.Sum(i => i.Total), false)).OrderBy(i => i.Key),
            .. all.Where(l => l.Gang > 0).GroupBy(l => l.Gang).OrderBy(g => g.Key).Select(g => ($"{g.Key}-gang box", g.Sum(quantity), true))];

        static IEnumerable<(string Code, int Number)> Items(IOpening o) => o.Contents.Length == 0 ? [(o.DeviceCode, 1)] : o.Contents.Split(',').Select(p => p.Split(':')).Select(p => (p[0], int.Parse(p[1])));
    }
}

/// <summary>The master command's own final checks, done by code on the lists as they stand, the checker's changes included.</summary>
public static class ListCheck
{
    public static bool OwnerSuppliesFixtures(Job job) => job.FixturesBy?.Contains("owner", StringComparison.OrdinalIgnoreCase) == true;
    private static bool IsFixture(string code) => code.StartsWith("light_", StringComparison.Ordinal) || code == "fan_ceiling";

    public static ListFacts? Facts(Job job) => job.ListFacts is null ? null : JsonSerializer.Deserialize<ListFacts>(job.ListFacts);

    public static List<int> PanelCounts(MaterialLine m) => m.PanelCounts.Length == 0 ? [] : m.PanelCounts.Split(',').Select(int.Parse).ToList();

    /// <summary>Boxes of each gang size: receptacles and 1-gang switches share the 1-gang box, and a 240V receptacle takes a 2-gang one.</summary>
    public static Dictionary<int, int> GangBoxes(IReadOnlyDictionary<string, int> n) => new()
    {
        [1] = n["receptacle"] + n["receptacle_gfci"] + n["box_1"], [2] = n["box_2"] + n["receptacle_240"], [3] = n["box_3"], [4] = n["box_4"], [5] = n["box_5"]
    };

    public static List<string> Problems(Job job, IReadOnlyCollection<MaterialLine> lines, ListFacts? facts)
    {
        var problems = new List<string>();
        var kept = lines.Where(l => l.Quantity > 0).ToList();
        var n = ApprovedCount.All(job);
        decimal Sum(Func<MaterialLine, bool> which) => kept.Where(which).Sum(l => l.Quantity);

        // Floor, pop-up and ceiling receptacles may come with a plate of their own.
        var ownPlates = n["receptacle_floor"] + n["receptacle_popup"] + n["receptacle_ceiling"];
        foreach (var (gang, need) in GangBoxes(n))
        {
            var size = gang == 5 ? "5-gang or larger" : $"{gang}-gang";
            bool Is(MaterialLine l) => gang == 5 ? l.Gang >= 5 : l.Gang == gang;
            Compare($"{size} boxes on the rough list", need, Sum(l => l.Category == "gang_box" && Is(l)));
            Compare($"{size} plates on the trim list", need, Sum(l => l.Category == "plate" && Is(l)), gang == 1 ? ownPlates : 0);
        }
        Compare("Weatherproof boxes on the rough list", n["receptacle_wp"], Sum(l => l.Category == "weatherproof_box"));
        Compare("In-use covers on the trim list", n["receptacle_wp"], Sum(l => l.Category == "cover"));
        Compare("Fan-rated boxes on the rough list", n["fan_ceiling"] + n["fan_wired_light"] + n["fan_wired"], Sum(l => l.Category == "fan_box"));
        Compare("Round wall boxes on the rough list", n["light_wall"] + n["light_exterior"], Sum(l => l.Category == "wall_box"), n["light_flood"]);
        Compare("Floor boxes on the rough list", n["receptacle_floor"], Sum(l => l.Category == "floor_box"));
        Compare("Counter pop-up units on the rough list", n["receptacle_popup"], Sum(l => l.Category == "popup_unit"));
        Compare("Boxes for ceiling receptacles on the rough list", n["receptacle_ceiling"], Sum(l => l.Category == "ceiling_outlet_box"));
        Compare("Exhaust fans on the rough list", n["fan_exhaust"], Sum(l => l.Category == "exhaust_fan"));
        foreach (var d in Catalog.Counted.Where(d => d.Code != "fan_exhaust" && !(IsFixture(d.Code) && OwnerSuppliesFixtures(job))))
        {
            var have = Sum(l => l.Category == "device" && l.DeviceCode == d.Code);
            if (d.Code != "receptacle_popup" || have != 0) Compare($"{d.Name} on the trim list", n[d.Code], have); // a pop-up unit comes with its receptacle
        }

        problems.AddRange(kept.Where(l => MasterCommand.Categories.TryGetValue(l.Category, out var c) && c.List is { } right && l.List != right).Select(l => $"On the wrong list: {l.Description}"));
        var rough = kept.Where(l => l.List == MaterialList.Rough).Select(l => l.Description.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        problems.AddRange(kept.Where(l => l.List == MaterialList.Trim && rough.Contains(l.Description.Trim())).Select(l => $"On both lists: {l.Description}"));

        var breakers = kept.Where(l => l.Category == "breaker").ToList();
        foreach (var b in breakers)
        {
            var counts = PanelCounts(b);
            if (counts.Count != (facts?.Panels.Count ?? 0) || counts.Sum() != b.Quantity) problems.Add($"{b.Description}: {b.Quantity:0.##} on the trim list, but the panels have {counts.Sum()}");
            if (b.Poles == 0) problems.Add($"{b.Description}: the number of spaces it takes is missing");
        }
        for (var i = 0; i < (facts?.Panels.Count ?? 0); i++)
        {
            var panel = facts!.Panels[i];
            var used = SpacesUsed(breakers, panel, i);
            if (panel.Spaces - used < 0.2 * panel.Spaces) problems.Add($"{panel.Name}: {used} of {panel.Spaces} spaces are used, so less than 20% stay empty");
        }
        problems.AddRange(kept.Where(l => l.Category == "wire" && l.Feet is null).Select(l => $"{l.Description}: the estimated feet are missing"));
        return problems;

        void Compare(string what, decimal need, decimal have, decimal extra = 0)
        {
            if (have < need || have > need + extra) problems.Add($"{what}: the count has {need:0.##}, the list has {have:0.##}");
        }
    }

    public static int SpacesUsed(IEnumerable<MaterialLine> breakers, PanelInfo panel, int index) => panel.SurgeSpaces + breakers.Sum(b => PanelCounts(b).ElementAtOrDefault(index) * b.Poles);
}
