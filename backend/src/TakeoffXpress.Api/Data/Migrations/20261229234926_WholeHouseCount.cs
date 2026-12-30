using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace TakeoffXpress.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class WholeHouseCount : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "Feet",
                schema: "takeoff",
                table: "MaterialLines",
                type: "decimal(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PanelCounts",
                schema: "takeoff",
                table: "MaterialLines",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "Poles",
                schema: "takeoff",
                table: "MaterialLines",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "AcUnits",
                schema: "takeoff",
                table: "Jobs",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CarCharger",
                schema: "takeoff",
                table: "Jobs",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ElectricOrGas",
                schema: "takeoff",
                table: "Jobs",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ListFacts",
                schema: "takeoff",
                table: "Jobs",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MeterLocation",
                schema: "takeoff",
                table: "Jobs",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PanelLocations",
                schema: "takeoff",
                table: "Jobs",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Panels",
                schema: "takeoff",
                table: "Jobs",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ServiceSize",
                schema: "takeoff",
                table: "Jobs",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ServiceType",
                schema: "takeoff",
                table: "Jobs",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Sheets",
                schema: "takeoff",
                table: "Jobs",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "UtilityDistance",
                schema: "takeoff",
                table: "Jobs",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Symbols",
                schema: "takeoff",
                table: "CountRuns",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "data_jack",
                columns: new[] { "Hint", "Sort" },
                values: new object[] { "", 38 });

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "dimmer",
                columns: new[] { "Hint", "Sort" },
                values: new object[] { "", 10 });

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "disconnect",
                columns: new[] { "Hint", "Sort" },
                values: new object[] { "", 41 });

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "doorbell",
                columns: new[] { "Hint", "Sort" },
                values: new object[] { "", 23 });

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "equipment",
                columns: new[] { "Hint", "Sort" },
                values: new object[] { "", 40 });

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "fan_ceiling",
                columns: new[] { "Hint", "Sort" },
                values: new object[] { "", 18 });

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "fan_exhaust",
                columns: new[] { "Hint", "Sort" },
                values: new object[] { "", 19 });

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "light_ceiling",
                columns: new[] { "Hint", "Name", "Sort" },
                values: new object[] { "", "Ceiling light fixture", 14 });

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "light_exterior",
                columns: new[] { "Hint", "Name", "Sort" },
                values: new object[] { "", "Exterior wall light", 16 });

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "light_linear",
                columns: new[] { "Hint", "Sort" },
                values: new object[] { "", 37 });

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "light_pendant",
                columns: new[] { "Hint", "Sort" },
                values: new object[] { "", 34 });

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "light_recessed",
                columns: new[] { "Hint", "Sort" },
                values: new object[] { "", 35 });

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "light_stair",
                columns: new[] { "Hint", "Sort" },
                values: new object[] { "", 36 });

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "light_wall",
                columns: new[] { "Hint", "Name", "Sort" },
                values: new object[] { "", "Vanity or indoor wall light", 15 });

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "other",
                columns: new[] { "Hint", "Sort" },
                values: new object[] { "", 43 });

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "panel",
                columns: new[] { "Hint", "Sort" },
                values: new object[] { "", 42 });

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "receptacle",
                column: "Hint",
                value: "");

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "receptacle_240",
                columns: new[] { "Hint", "Name" },
                values: new object[] { "", "240V receptacle" });

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "receptacle_gfci",
                columns: new[] { "Hint", "Name" },
                values: new object[] { "", "GFCI receptacle, indoor or garage" });

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "receptacle_special",
                columns: new[] { "Hint", "Sort" },
                values: new object[] { "", 32 });

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "receptacle_wp",
                columns: new[] { "Hint", "Name" },
                values: new object[] { "", "Weatherproof GFCI receptacle" });

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "sensor",
                columns: new[] { "Hint", "Sort" },
                values: new object[] { "", 33 });

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "smoke_co",
                columns: new[] { "Hint", "Name", "Sort" },
                values: new object[] { "", "Smoke/CO alarm", 21 });

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "switch_1p",
                columns: new[] { "Hint", "Sort" },
                values: new object[] { "", 7 });

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "switch_3w",
                columns: new[] { "Hint", "Sort" },
                values: new object[] { "", 8 });

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "switch_4w",
                columns: new[] { "Hint", "Sort" },
                values: new object[] { "", 9 });

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "thermostat",
                columns: new[] { "Hint", "Sort" },
                values: new object[] { "", 24 });

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "tv_jack",
                columns: new[] { "Hint", "Sort" },
                values: new object[] { "", 39 });

            migrationBuilder.InsertData(
                schema: "takeoff",
                table: "Devices",
                columns: new[] { "Code", "Hint", "Name", "Sort" },
                values: new object[,]
                {
                    { "box_1", "", "Switch box, 1-gang", 25 },
                    { "box_2", "", "Switch box, 2-gang", 26 },
                    { "box_3", "", "Switch box, 3-gang", 27 },
                    { "box_4", "", "Switch box, 4-gang", 28 },
                    { "box_5", "", "Switch box, 5-gang or larger", 29 },
                    { "fan_wired", "", "Wired fan location with no light drawn", 31 },
                    { "fan_wired_light", "", "Wired fan location with a light drawn", 30 },
                    { "light_flood", "", "Flood light", 17 },
                    { "light_led_dry", "", "Recessed or surface LED light, dry location", 11 },
                    { "light_led_outdoor", "", "Recessed or surface LED light, outdoor", 13 },
                    { "light_led_wet", "", "Recessed or surface LED light, tub or shower", 12 },
                    { "receptacle_ceiling", "", "Ceiling receptacle", 6 },
                    { "receptacle_floor", "", "Floor receptacle", 4 },
                    { "receptacle_popup", "", "Counter pop-up receptacle", 5 },
                    { "smoke", "", "Smoke alarm", 20 },
                    { "tv_data", "", "TV or data outlet", 22 }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "box_1");

            migrationBuilder.DeleteData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "box_2");

            migrationBuilder.DeleteData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "box_3");

            migrationBuilder.DeleteData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "box_4");

            migrationBuilder.DeleteData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "box_5");

            migrationBuilder.DeleteData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "fan_wired");

            migrationBuilder.DeleteData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "fan_wired_light");

            migrationBuilder.DeleteData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "light_flood");

            migrationBuilder.DeleteData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "light_led_dry");

            migrationBuilder.DeleteData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "light_led_outdoor");

            migrationBuilder.DeleteData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "light_led_wet");

            migrationBuilder.DeleteData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "receptacle_ceiling");

            migrationBuilder.DeleteData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "receptacle_floor");

            migrationBuilder.DeleteData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "receptacle_popup");

            migrationBuilder.DeleteData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "smoke");

            migrationBuilder.DeleteData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "tv_data");

            migrationBuilder.DropColumn(
                name: "Feet",
                schema: "takeoff",
                table: "MaterialLines");

            migrationBuilder.DropColumn(
                name: "PanelCounts",
                schema: "takeoff",
                table: "MaterialLines");

            migrationBuilder.DropColumn(
                name: "Poles",
                schema: "takeoff",
                table: "MaterialLines");

            migrationBuilder.DropColumn(
                name: "AcUnits",
                schema: "takeoff",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "CarCharger",
                schema: "takeoff",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "ElectricOrGas",
                schema: "takeoff",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "ListFacts",
                schema: "takeoff",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "MeterLocation",
                schema: "takeoff",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "PanelLocations",
                schema: "takeoff",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "Panels",
                schema: "takeoff",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "ServiceSize",
                schema: "takeoff",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "ServiceType",
                schema: "takeoff",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "Sheets",
                schema: "takeoff",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "UtilityDistance",
                schema: "takeoff",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "Symbols",
                schema: "takeoff",
                table: "CountRuns");

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "data_jack",
                columns: new[] { "Hint", "Sort" },
                values: new object[] { "Marked with a triangle, or D.", 20 });

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "dimmer",
                columns: new[] { "Hint", "Sort" },
                values: new object[] { "Marked SD or D at a switch.", 8 });

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "disconnect",
                columns: new[] { "Hint", "Sort" },
                values: new object[] { "Outdoor or equipment disconnect.", 25 });

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "doorbell",
                columns: new[] { "Hint", "Sort" },
                values: new object[] { "Button or chime.", 22 });

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "equipment",
                columns: new[] { "Hint", "Sort" },
                values: new object[] { "Dishwasher, disposal, furnace, water heater or other direct connection.", 24 });

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "fan_ceiling",
                columns: new[] { "Hint", "Sort" },
                values: new object[] { "Paddle fan, with or without light.", 17 });

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "fan_exhaust",
                columns: new[] { "Hint", "Sort" },
                values: new object[] { "Bath or utility exhaust fan.", 18 });

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "light_ceiling",
                columns: new[] { "Hint", "Name", "Sort" },
                values: new object[] { "Surface-mounted ceiling fixture.", "Surface light", 10 });

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "light_exterior",
                columns: new[] { "Hint", "Name", "Sort" },
                values: new object[] { "Outdoor wall or soffit light. A plain WP circle without receptacle bars is usually this.", "Exterior light", 15 });

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "light_linear",
                columns: new[] { "Hint", "Sort" },
                values: new object[] { "Troffer, strip or fluorescent-style fixture.", 16 });

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "light_pendant",
                columns: new[] { "Hint", "Sort" },
                values: new object[] { "Hanging fixture.", 11 });

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "light_recessed",
                columns: new[] { "Hint", "Sort" },
                values: new object[] { "Recessed can or wafer light.", 12 });

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "light_stair",
                columns: new[] { "Hint", "Sort" },
                values: new object[] { "Step or stair light.", 14 });

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "light_wall",
                columns: new[] { "Hint", "Name", "Sort" },
                values: new object[] { "Indoor sconce or vanity light.", "Wall or vanity light", 13 });

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "other",
                columns: new[] { "Hint", "Sort" },
                values: new object[] { "Any electrical item not in this list. Describe it.", 27 });

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "panel",
                columns: new[] { "Hint", "Sort" },
                values: new object[] { "Main or sub panel.", 26 });

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "receptacle",
                column: "Hint",
                value: "Standard 120 V receptacle, including split-wired. A quad is a 2-gang box with 2.");

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "receptacle_240",
                columns: new[] { "Hint", "Name" },
                values: new object[] { "Range, dryer or other 240 V outlet.", "240 V receptacle" });

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "receptacle_gfci",
                columns: new[] { "Hint", "Name" },
                values: new object[] { "Marked GFI or GFCI, indoors.", "GFCI receptacle" });

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "receptacle_special",
                columns: new[] { "Hint", "Sort" },
                values: new object[] { "Floor, USB, isolated-ground, clock or other special outlet. Say what it is in the note.", 4 });

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "receptacle_wp",
                columns: new[] { "Hint", "Name" },
                values: new object[] { "Outdoor receptacle marked WP.", "Weatherproof receptacle" });

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "sensor",
                columns: new[] { "Hint", "Sort" },
                values: new object[] { "Wall or ceiling occupancy or vacancy sensor.", 9 });

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "smoke_co",
                columns: new[] { "Hint", "Name", "Sort" },
                values: new object[] { "Marked SD, CO or SD/CO on a ceiling.", "Smoke or CO alarm", 19 });

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "switch_1p",
                columns: new[] { "Hint", "Sort" },
                values: new object[] { "Marked S.", 5 });

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "switch_3w",
                columns: new[] { "Hint", "Sort" },
                values: new object[] { "Marked S3.", 6 });

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "switch_4w",
                columns: new[] { "Hint", "Sort" },
                values: new object[] { "Marked S4.", 7 });

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "thermostat",
                columns: new[] { "Hint", "Sort" },
                values: new object[] { "Marked T in a circle or square.", 23 });

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "tv_jack",
                columns: new[] { "Hint", "Sort" },
                values: new object[] { "Coax outlet, marked TV.", 21 });
        }
    }
}
