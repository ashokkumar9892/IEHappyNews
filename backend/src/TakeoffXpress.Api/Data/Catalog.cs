namespace TakeoffXpress.Api.Data;

/// <summary>
/// Starting devices, materials and recipes. The amounts are ordinary allowances for wood-frame houses wired with NM-B cable. They are a
/// starting point, not a standard: the checker corrects them on the Recipes page, and commercial work (EMT, MC) needs its own.
/// </summary>
public static class Catalog
{
    public const string Other = "other";

    public static readonly Device[] Devices = new (string Code, string Name, string Hint)[]
    {
        ("receptacle", "Duplex receptacle", "Standard 120 V receptacle, including split-wired. Count a quad as 2."),
        ("receptacle_gfci", "GFCI receptacle", "Marked GFI or GFCI, indoors."),
        ("receptacle_wp", "Weatherproof receptacle", "Outdoor receptacle marked WP."),
        ("receptacle_240", "240 V receptacle", "Range, dryer or other 240 V outlet."),
        ("switch_1p", "Single-pole switch", "Marked S."),
        ("switch_3w", "3-way switch", "Marked S3."),
        ("switch_4w", "4-way switch", "Marked S4."),
        ("dimmer", "Dimmer switch", "Marked SD or D at a switch."),
        ("sensor", "Occupancy sensor", "Wall or ceiling occupancy or vacancy sensor."),
        ("light_ceiling", "Ceiling light", "Surface or pendant fixture outlet."),
        ("light_recessed", "Recessed light", "Recessed can or wafer light."),
        ("light_wall", "Wall light", "Indoor sconce or vanity light."),
        ("light_exterior", "Exterior light", "Outdoor wall or soffit light."),
        ("light_linear", "Linear light", "Troffer, strip or fluorescent-style fixture."),
        ("fan_ceiling", "Ceiling fan", "Paddle fan, with or without light."),
        ("fan_exhaust", "Exhaust fan", "Bath or utility exhaust fan."),
        ("smoke_co", "Smoke or CO alarm", "Marked SD, CO or SD/CO on a ceiling."),
        ("data_jack", "Data or phone outlet", "Marked with a triangle, or D, T."),
        ("tv_jack", "TV outlet", "Coax outlet, marked TV."),
        ("equipment", "Hard-wired equipment", "Dishwasher, disposal, furnace, water heater or other direct connection."),
        ("disconnect", "Disconnect switch", "Outdoor or equipment disconnect."),
        ("panel", "Panelboard", "Main or sub panel."),
        (Other, "Other", "Any electrical item not in this list. Describe it."),
    }.Select((d, i) => new Device { Code = d.Code, Name = d.Name, Hint = d.Hint, Sort = i }).ToArray();

    public static readonly Material[] Materials = new (string Description, string Unit, decimal Multiple)[]
    {
        /* 1*/ ("Duplex receptacle, 15 A, tamper-resistant", "ea", 1), /* 2*/ ("GFCI receptacle, 20 A, tamper-resistant", "ea", 1),
        /* 3*/ ("GFCI receptacle, 20 A, weather-resistant", "ea", 1), /* 4*/ ("In-use weatherproof cover, 1-gang", "ea", 1),
        /* 5*/ ("Range/dryer receptacle, 240 V (confirm 30 A or 50 A)", "ea", 1), /* 6*/ ("Switch, single-pole, 15 A", "ea", 1),
        /* 7*/ ("Switch, 3-way, 15 A", "ea", 1), /* 8*/ ("Switch, 4-way, 15 A", "ea", 1), /* 9*/ ("Dimmer, LED-rated", "ea", 1),
        /*10*/ ("Occupancy sensor", "ea", 1), /*11*/ ("Nail-on box, 1-gang", "ea", 1), /*12*/ ("Nail-on box, 2-gang", "ea", 1),
        /*13*/ ("Ceiling box, round", "ea", 1), /*14*/ ("Fan-rated ceiling box", "ea", 1), /*15*/ ("Weatherproof box, 1-gang", "ea", 1),
        /*16*/ ("Receptacle plate, 1-gang", "ea", 1), /*17*/ ("Decorator plate, 1-gang", "ea", 1), /*18*/ ("Switch plate, 1-gang", "ea", 1),
        /*19*/ ("Recessed LED light", "ea", 1), /*20*/ ("Smoke/CO alarm, 120 V with battery backup", "ea", 1),
        /*21*/ ("NM-B cable 14/2 with ground", "ft", 250), /*22*/ ("NM-B cable 14/3 with ground", "ft", 250),
        /*23*/ ("NM-B cable 12/2 with ground", "ft", 250), /*24*/ ("NM-B cable 10/3 with ground (confirm size)", "ft", 25),
        /*25*/ ("Cat 6 cable", "ft", 1000), /*26*/ ("RG-6 coax cable", "ft", 500), /*27*/ ("Data jack and plate", "ea", 1),
        /*28*/ ("Coax jack and plate", "ea", 1), /*29*/ ("Low-voltage bracket, 1-gang", "ea", 1), /*30*/ ("Wire connectors", "ea", 100),
        /*31*/ ("Cable staples", "ea", 100), /*32*/ ("Exhaust fan (confirm size)", "ea", 1), /*33*/ ("Disconnect switch (confirm rating)", "ea", 1),
        /*34*/ ("Panelboard (confirm size and breakers)", "ea", 1), /*35*/ ("Light fixture, ceiling (confirm type)", "ea", 1),
        /*36*/ ("Light fixture, wall (confirm type)", "ea", 1), /*37*/ ("Light fixture, exterior (confirm type)", "ea", 1),
        /*38*/ ("Light fixture, linear (confirm type)", "ea", 1), /*39*/ ("Ceiling fan (confirm type)", "ea", 1),
    }.Select((m, i) => new Material { Id = i + 1, Description = m.Description, Unit = m.Unit, OrderMultiple = m.Multiple }).ToArray();

    private static readonly Dictionary<string, (int Material, decimal Quantity)[]> Amounts = new()
    {
        ["receptacle"] = [(1, 1), (11, 1), (16, 1), (23, 20), (30, 3), (31, 5)],
        ["receptacle_gfci"] = [(2, 1), (11, 1), (17, 1), (23, 25), (30, 3), (31, 6)],
        ["receptacle_wp"] = [(3, 1), (15, 1), (4, 1), (23, 30), (30, 3), (31, 6)],
        ["receptacle_240"] = [(5, 1), (12, 1), (24, 40), (31, 10)],
        ["switch_1p"] = [(6, 1), (11, 1), (18, 1), (21, 20), (30, 3), (31, 5)],
        ["switch_3w"] = [(7, 1), (11, 1), (18, 1), (22, 25), (30, 4), (31, 6)],
        ["switch_4w"] = [(8, 1), (11, 1), (18, 1), (22, 30), (30, 4), (31, 7)],
        ["dimmer"] = [(9, 1), (11, 1), (17, 1), (21, 20), (30, 3), (31, 5)],
        ["sensor"] = [(10, 1), (11, 1), (17, 1), (21, 20), (30, 3), (31, 5)],
        ["light_ceiling"] = [(35, 1), (13, 1), (21, 20), (30, 3), (31, 5)],
        ["light_recessed"] = [(19, 1), (21, 12), (30, 3), (31, 3)],
        ["light_wall"] = [(36, 1), (13, 1), (21, 20), (30, 3), (31, 5)],
        ["light_exterior"] = [(37, 1), (13, 1), (21, 30), (30, 3), (31, 6)],
        ["light_linear"] = [(38, 1), (21, 20), (30, 3), (31, 5)],
        ["fan_ceiling"] = [(39, 1), (14, 1), (22, 25), (30, 4), (31, 6)],
        ["fan_exhaust"] = [(32, 1), (21, 25), (30, 3), (31, 6)],
        ["smoke_co"] = [(20, 1), (13, 1), (22, 25), (30, 4), (31, 6)],
        ["data_jack"] = [(27, 1), (29, 1), (25, 75)],
        ["tv_jack"] = [(28, 1), (29, 1), (26, 75)],
        ["equipment"] = [(23, 35), (30, 3), (31, 8)],
        ["disconnect"] = [(33, 1)],
        ["panel"] = [(34, 1)],
    };

    public static readonly RecipeLine[] Recipes =
        Amounts.SelectMany(a => a.Value.Select(m => new RecipeLine { DeviceCode = a.Key, MaterialId = m.Material, Quantity = m.Quantity })).ToArray();
}
