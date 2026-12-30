namespace TakeoffXpress.Api.Data;

/// <summary>What the programs count. The names are the exact names in the master command, and the programs answer with them.</summary>
public static class Catalog
{
    private static Device[] Make(int first, params (string Code, string Name)[] items) => items.Select((d, i) => new Device { Code = d.Code, Name = d.Name, Sort = first + i }).ToArray();

    public static readonly Device[] Counted = Make(0,
        ("receptacle", "Duplex receptacle"), ("receptacle_gfci", "GFCI receptacle, indoor or garage"), ("receptacle_wp", "Weatherproof GFCI receptacle"), ("receptacle_240", "240V receptacle"),
        ("receptacle_floor", "Floor receptacle"), ("receptacle_popup", "Counter pop-up receptacle"), ("receptacle_ceiling", "Ceiling receptacle"),
        ("switch_1p", "Single-pole switch"), ("switch_3w", "3-way switch"), ("switch_4w", "4-way switch"), ("dimmer", "Dimmer switch"),
        ("light_led_dry", "Recessed or surface LED light, dry location"), ("light_led_wet", "Recessed or surface LED light, tub or shower"), ("light_led_outdoor", "Recessed or surface LED light, outdoor"),
        ("light_ceiling", "Ceiling light fixture"), ("light_wall", "Vanity or indoor wall light"), ("light_exterior", "Exterior wall light"), ("light_flood", "Flood light"),
        ("fan_ceiling", "Ceiling fan"), ("fan_exhaust", "Exhaust fan"), ("smoke", "Smoke alarm"), ("smoke_co", "Smoke/CO alarm"), ("tv_data", "TV or data outlet"), ("doorbell", "Doorbell"), ("thermostat", "Thermostat"));

    /// <summary>Boxes and wired locations, which are not added into the device total.</summary>
    public static readonly Device[] Boxes = Make(Counted.Length,
        ("box_1", "Switch box, 1-gang"), ("box_2", "Switch box, 2-gang"), ("box_3", "Switch box, 3-gang"), ("box_4", "Switch box, 4-gang"), ("box_5", "Switch box, 5-gang or larger"),
        ("fan_wired_light", "Wired fan location with a light drawn"), ("fan_wired", "Wired fan location with no light drawn"));

    public static readonly Device[] Items = [.. Counted, .. Boxes];

    /// <summary>Only in jobs counted before version 2 of the master command.</summary>
    private static readonly Device[] Earlier = Make(Items.Length,
        ("receptacle_special", "Special-purpose receptacle"), ("sensor", "Occupancy sensor"), ("light_pendant", "Pendant or chandelier"), ("light_recessed", "Recessed light"), ("light_stair", "Stair light"),
        ("light_linear", "Linear light"), ("data_jack", "Data or phone outlet"), ("tv_jack", "TV outlet"), ("equipment", "Hard-wired equipment"), ("disconnect", "Disconnect switch"), ("panel", "Panelboard"), ("other", "Other"));

    public static readonly Device[] All = [.. Items, .. Earlier];
    private static readonly Dictionary<string, Device> ByCode = All.ToDictionary(d => d.Code), ByName = Items.ToDictionary(d => d.Name);

    public static Device Of(string code) => ByCode[code];
    /// <summary>The code of an exact name from the master command, or null.</summary>
    public static string? CodeOf(string? name) => name is not null && ByName.TryGetValue(name, out var d) ? d.Code : null;
}
