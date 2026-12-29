using System.Text.RegularExpressions;
using TakeoffXpress.Api.Data;

namespace TakeoffXpress.Api.Services;

/// <summary>What is in one opening.</summary>
public static class Opening
{
    /// <summary>Device codes and how many of each one opening has.</summary>
    public static List<(string Code, int Number)> Items(IOpening o) => o.Contents.Length == 0
        ? [(o.DeviceCode, 1)]
        : o.Contents.Split(',').Select(p => p.Split(':')).Select(p => (p[0], int.Parse(p[1]))).ToList();

    /// <summary>Writes the same contents the same way every time, whatever order they came in.</summary>
    public static void Fill(IOpening o, IEnumerable<(string Code, int Number)> items)
    {
        var sorted = items.GroupBy(i => i.Code).Select(g => (Code: g.Key, Number: g.Sum(i => i.Number))).OrderBy(i => Array.FindIndex(Catalog.Devices, d => d.Code == i.Code)).ToList();
        o.DeviceCode = sorted[0].Code;
        o.Contents = sorted is [(_, 1)] ? "" : string.Join(',', sorted.Select(i => $"{i.Code}:{i.Number}"));
    }

    /// <summary>"4-gang box: 2 x Single-pole switch, 2 x Duplex receptacle", or just "Recessed light".</summary>
    public static string Label(IOpening o, IReadOnlyDictionary<string, Device> devices) => (o.Gang > 0 ? $"{o.Gang}-gang box: " : "") + Contents(o, devices);

    public static string Contents(IOpening o, IReadOnlyDictionary<string, Device> devices) =>
        string.Join(", ", Items(o).Select(i => (i.Number > 1 ? $"{i.Number} x " : "") + Name(i.Code, o.Description, devices)));

    public static string Name(string code, string description, IReadOnlyDictionary<string, Device> devices) => code == Catalog.Other && description.Length > 0 ? description : devices[code].Name;

    /// <summary>Goes in a gang box, so its box must have a size and it is installed at trim.</summary>
    public static bool IsBoxDevice(string code) => code.StartsWith("receptacle", StringComparison.Ordinal) || code.StartsWith("switch", StringComparison.Ordinal) || code == "dimmer";
}

/// <summary>What makes two lines the same line: the room and the box setup, however each program wrote the room's name.</summary>
public readonly record struct LineKey(string Room, int Gang, string Setup, string Description)
{
    private static LineKey Of(string room, IOpening o)
    {
        var items = Opening.Items(o);
        return new(Comparison.RoomKey(room), o.Gang, string.Join(',', items.Select(i => $"{i.Code}:{i.Number}")), items.Any(i => i.Code == Catalog.Other) ? Comparison.RoomKey(o.Description) : "");
    }
    public static LineKey Of(CountLine l) => Of(l.Room, l);
    public static LineKey Of(ReviewLine l) => Of(l.Room, l);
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

    /// <summary>One line per room and box setup, flagged when the programs disagree or one of them was unsure.</summary>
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
            if (Opening.Items(first).Any(i => i.Code == Catalog.Other)) reasons.Add("Not a catalog item: check the description");
            var inside = Opening.Items(first);
            if (first.Gang > 0 && inside.Sum(i => i.Number) > first.Gang) reasons.Add($"{inside.Sum(i => i.Number)} devices do not fit a {first.Gang}-gang box");
            if (first.Gang == 0 && inside.Any(i => Opening.IsBoxDevice(i.Code))) reasons.Add("The gang size is not known");
            if (quantity == 0 && reasons.Count == 0) continue;
            result.Add(new ReviewLine
            {
                Room = names[group.Key.Room], DeviceCode = first.DeviceCode, Description = first.Description, Quantity = quantity,
                Gang = first.Gang, Contents = first.Contents, Sheet = group.Select(x => x.Line.Sheet).FirstOrDefault(x => x is not null),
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
            keep.Sheet ??= line.Sheet;
        }
        foreach (var gone in old.Values.SelectMany(l => l).Where(l => l is { Confirmed: false, AddedByChecker: false })) job.Lines.Remove(gone);
    }
}
