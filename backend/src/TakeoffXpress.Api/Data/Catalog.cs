namespace TakeoffXpress.Api.Data;

/// <summary>What the programs count.</summary>
public static class Catalog
{
    public const string Other = "other";

    public static readonly Device[] Devices = new (string Code, string Name, string Hint)[]
    {
        ("receptacle", "Duplex receptacle", "Standard 120 V receptacle, including split-wired. A quad is a 2-gang box with 2."),
        ("receptacle_gfci", "GFCI receptacle", "Marked GFI or GFCI, indoors."),
        ("receptacle_wp", "Weatherproof receptacle", "Outdoor receptacle marked WP."),
        ("receptacle_240", "240 V receptacle", "Range, dryer or other 240 V outlet."),
        ("receptacle_special", "Special-purpose receptacle", "Floor, USB, isolated-ground, clock or other special outlet. Say what it is in the note."),
        ("switch_1p", "Single-pole switch", "Marked S."),
        ("switch_3w", "3-way switch", "Marked S3."),
        ("switch_4w", "4-way switch", "Marked S4."),
        ("dimmer", "Dimmer switch", "Marked SD or D at a switch."),
        ("sensor", "Occupancy sensor", "Wall or ceiling occupancy or vacancy sensor."),
        ("light_ceiling", "Surface light", "Surface-mounted ceiling fixture."),
        ("light_pendant", "Pendant or chandelier", "Hanging fixture."),
        ("light_recessed", "Recessed light", "Recessed can or wafer light."),
        ("light_wall", "Wall or vanity light", "Indoor sconce or vanity light."),
        ("light_stair", "Stair light", "Step or stair light."),
        ("light_exterior", "Exterior light", "Outdoor wall or soffit light. A plain WP circle without receptacle bars is usually this."),
        ("light_linear", "Linear light", "Troffer, strip or fluorescent-style fixture."),
        ("fan_ceiling", "Ceiling fan", "Paddle fan, with or without light."),
        ("fan_exhaust", "Exhaust fan", "Bath or utility exhaust fan."),
        ("smoke_co", "Smoke or CO alarm", "Marked SD, CO or SD/CO on a ceiling."),
        ("data_jack", "Data or phone outlet", "Marked with a triangle, or D."),
        ("tv_jack", "TV outlet", "Coax outlet, marked TV."),
        ("doorbell", "Doorbell", "Button or chime."),
        ("thermostat", "Thermostat", "Marked T in a circle or square."),
        ("equipment", "Hard-wired equipment", "Dishwasher, disposal, furnace, water heater or other direct connection."),
        ("disconnect", "Disconnect switch", "Outdoor or equipment disconnect."),
        ("panel", "Panelboard", "Main or sub panel."),
        (Other, "Other", "Any electrical item not in this list. Describe it."),
    }.Select((d, i) => new Device { Code = d.Code, Name = d.Name, Hint = d.Hint, Sort = i }).ToArray();
}
