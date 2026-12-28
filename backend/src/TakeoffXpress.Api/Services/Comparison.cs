using System.Text.RegularExpressions;
using TakeoffXpress.Api.Data;

namespace TakeoffXpress.Api.Services;

/// <summary>What makes two lines the same line: the room and the device, however each program wrote the room's name.</summary>
public readonly record struct LineKey(string Room, string Device, string Description)
{
    public static LineKey Of(string room, string device, string description) =>
        new(Comparison.RoomKey(room), device, device == Catalog.Other ? Comparison.RoomKey(description) : "");
    public static LineKey Of(CountLine l) => Of(l.Room, l.DeviceCode, l.Description);
    public static LineKey Of(ReviewLine l) => Of(l.Room, l.DeviceCode, l.Description);
}

public static partial class Comparison
{
    public const int Programs = 3;

    [GeneratedRegex(@"[^\p{L}\p{N}]+")] private static partial Regex NotWord();
    [GeneratedRegex(@"(?<=\p{L})(?=\p{N})")] private static partial Regex LetterThenDigit();

    private static readonly Dictionary<string, string> SameWord = new()
    {
        ["master"] = "primary", ["mstr"] = "primary", ["bdrm"] = "bedroom", ["bdr"] = "bedroom", ["br"] = "bedroom", ["bed"] = "bedroom", ["bedrm"] = "bedroom",
        ["bath"] = "bathroom", ["ba"] = "bathroom", ["bathrm"] = "bathroom", ["kit"] = "kitchen", ["liv"] = "living", ["din"] = "dining", ["rm"] = "room",
        ["gar"] = "garage", ["ldry"] = "laundry", ["mech"] = "mechanical", ["elec"] = "electrical", ["clos"] = "closet", ["ext"] = "exterior"
    };

    /// <summary>"BEDROOM #2", "Bedroom 02" and "Bdrm 2" are one room. "Bedroom 2" and "Bedroom 3" never are.</summary>
    public static string RoomKey(string name)
    {
        var words = NotWord().Split(LetterThenDigit().Replace(name.ToLowerInvariant(), " ")).Where(w => w.Length > 0)
            .Select(w => SameWord.GetValueOrDefault(w, w.TrimStart('0') is { Length: > 0 } t ? t : "0"));
        return string.Join(' ', words);
    }

    /// <summary>One line per room and device, flagged when the programs disagree or one of them was unsure.</summary>
    public static List<ReviewLine> Compare(IReadOnlyCollection<CountRun> runs)
    {
        var counted = runs.Where(r => r.Status == RunStatus.Succeeded).OrderBy(r => r.Counter, StringComparer.Ordinal).ToList();
        // Each room is shown under one name, the first way it was written.
        var names = counted.SelectMany(r => r.Lines).GroupBy(l => RoomKey(l.Room)).ToDictionary(g => g.Key, g => g.First().Room);
        var result = new List<ReviewLine>();
        foreach (var group in counted.SelectMany(r => r.Lines.Select(l => (Run: r, Line: l))).GroupBy(x => LineKey.Of(x.Line)))
        {
            // A program that left the line out counted none.
            var counts = counted.Select(r => (r.Counter, Quantity: group.Where(x => x.Run == r).Sum(x => x.Line.Quantity))).ToList();
            var reasons = new List<string>();
            int? quantity;
            if (counts.Select(c => c.Quantity).Distinct().Count() == 1)
            {
                quantity = counts[0].Quantity;
                if (counts.Count == 1) reasons.Add($"Only {counts[0].Counter} counted this job, so there is nothing to compare with");
            }
            else
            {
                quantity = counts.GroupBy(c => c.Quantity).Where(g => g.Count() * 2 > counts.Count).Select(g => (int?)g.Key).FirstOrDefault();
                reasons.Add($"Counts differ: {string.Join(", ", counts.Select(c => $"{c.Counter} {c.Quantity}"))}");
            }
            reasons.AddRange(group.Where(x => x.Line.Unsure).Select(x => $"{x.Run.Counter} was not sure{(x.Line.Note is { Length: > 0 } n ? $": {n}" : "")}").Distinct());
            var first = group.First().Line;
            if (first.DeviceCode == Catalog.Other) reasons.Add("Not a catalog item: check the description");
            if (quantity == 0 && reasons.Count == 0) continue;
            result.Add(new ReviewLine
            {
                Room = names[group.Key.Room], DeviceCode = first.DeviceCode, Description = first.Description, Quantity = quantity,
                Flag = reasons.Count == 0 ? null : Text.Cut(string.Join(". ", reasons), 1000)
            });
        }
        return result;
    }

    /// <summary>Puts a new comparison into the job without losing the checker's work. A checked line is asked about again only if the new count disagrees with it.</summary>
    public static void Apply(Job job, List<ReviewLine> fresh)
    {
        var old = job.Lines.GroupBy(LineKey.Of).ToDictionary(g => g.Key, g => g.ToList());
        var names = job.Lines.GroupBy(l => RoomKey(l.Room)).ToDictionary(g => g.Key, g => g.First().Room);
        foreach (var line in fresh)
        {
            line.Room = names.GetValueOrDefault(RoomKey(line.Room), line.Room);
            if (!old.Remove(LineKey.Of(line), out var mine))
            {
                job.Lines.Add(line);
                continue;
            }
            var keep = mine.FirstOrDefault(l => l.Confirmed) ?? mine[0];
            foreach (var extra in mine.Where(l => l != keep)) job.Lines.Remove(extra);
            if (!keep.Confirmed) keep.Quantity = line.Quantity;
            else if (line.Flag != keep.Flag && line.Quantity != keep.Quantity)
            {
                line.Flag = Text.Cut($"{line.Flag ?? $"The programs now agree on {line.Quantity}"}. You had entered {keep.Quantity}", 1000);
                keep.Confirmed = false;
            }
            keep.Flag = line.Flag;
        }
        foreach (var gone in old.Values.SelectMany(l => l).Where(l => l is { Confirmed: false, AddedByChecker: false })) job.Lines.Remove(gone);
    }
}

public static class MaterialBuilder
{
    /// <summary>Turns the count into materials, rounded up to how they are sold. The checker's own numbers and lines are kept.</summary>
    public static void Rebuild(Job job, IReadOnlyCollection<RecipeLine> recipes, IReadOnlyCollection<Material> materials)
    {
        var devices = job.Lines.Where(l => l.Quantity > 0).ToList();
        var fresh = devices.Join(recipes, l => l.DeviceCode, r => r.DeviceCode, (l, r) => (r.MaterialId, Total: l.Quantity!.Value * r.Quantity))
            .GroupBy(x => x.MaterialId).Join(materials, g => g.Key, m => m.Id, (g, m) =>
                new MaterialLine { MaterialId = m.Id, Description = m.Description, Unit = m.Unit, Calculated = RoundUp(g.Sum(x => x.Total), m.OrderMultiple) }).ToList();
        fresh.AddRange(devices.Where(l => l.DeviceCode == Catalog.Other).GroupBy(l => l.Description.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(g => new MaterialLine { Description = g.Key, Calculated = g.Sum(l => l.Quantity!.Value) }));

        static string Key(MaterialLine m) => m.MaterialId?.ToString() ?? "=" + m.Description.ToLowerInvariant();
        var existing = job.Materials.ToDictionary(Key);
        foreach (var line in fresh)
        {
            if (existing.Remove(Key(line), out var mine)) (mine.Description, mine.Unit, mine.Calculated) = (line.Description, mine.MaterialId is null ? mine.Unit : line.Unit, line.Calculated);
            else job.Materials.Add(line);
        }
        foreach (var left in existing.Values)
        {
            left.Calculated = 0;
            if (left.Override is null or 0) job.Materials.Remove(left);
        }
    }

    public static decimal RoundUp(decimal total, decimal multiple) => multiple <= 0 ? total : Math.Ceiling(total / multiple) * multiple;
}
