using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace TakeoffXpress.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class BoxesAndLists : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The Recipes and Materials tables are no longer used. They are left in place, because dropping them would delete what people entered.
            migrationBuilder.AddColumn<string>(
                name: "Contents",
                schema: "takeoff",
                table: "ReviewLines",
                type: "nvarchar(400)",
                maxLength: 400,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "Gang",
                schema: "takeoff",
                table: "ReviewLines",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "Sheet",
                schema: "takeoff",
                table: "ReviewLines",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Category",
                schema: "takeoff",
                table: "MaterialLines",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "DeviceCode",
                schema: "takeoff",
                table: "MaterialLines",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<bool>(
                name: "EstimateOnly",
                schema: "takeoff",
                table: "MaterialLines",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "Gang",
                schema: "takeoff",
                table: "MaterialLines",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "List",
                schema: "takeoff",
                table: "MaterialLines",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Note",
                schema: "takeoff",
                table: "MaterialLines",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Sort",
                schema: "takeoff",
                table: "MaterialLines",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "Verify",
                schema: "takeoff",
                table: "MaterialLines",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "BoxType",
                schema: "takeoff",
                table: "Jobs",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CountApprovedAt",
                schema: "takeoff",
                table: "Jobs",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DeviceStyle",
                schema: "takeoff",
                table: "Jobs",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FixturesBy",
                schema: "takeoff",
                table: "Jobs",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "JobAddress",
                schema: "takeoff",
                table: "Jobs",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ListError",
                schema: "takeoff",
                table: "Jobs",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ListModel",
                schema: "takeoff",
                table: "Jobs",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ListNotes",
                schema: "takeoff",
                table: "Jobs",
                type: "nvarchar(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "QuoteDate",
                schema: "takeoff",
                table: "Jobs",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RecessedType",
                schema: "takeoff",
                table: "Jobs",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "RoughDate",
                schema: "takeoff",
                table: "Jobs",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SquareFootage",
                schema: "takeoff",
                table: "Jobs",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "TrimDate",
                schema: "takeoff",
                table: "Jobs",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WiringMethod",
                schema: "takeoff",
                table: "Jobs",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Contents",
                schema: "takeoff",
                table: "CountLines",
                type: "nvarchar(400)",
                maxLength: 400,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "Gang",
                schema: "takeoff",
                table: "CountLines",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "Sheet",
                schema: "takeoff",
                table: "CountLines",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: true);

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
                column: "Sort",
                value: 8);

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "disconnect",
                column: "Sort",
                value: 25);

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "equipment",
                column: "Sort",
                value: 24);

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "fan_ceiling",
                column: "Sort",
                value: 17);

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "fan_exhaust",
                column: "Sort",
                value: 18);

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
                columns: new[] { "Hint", "Sort" },
                values: new object[] { "Outdoor wall or soffit light. A plain WP circle without receptacle bars is usually this.", 15 });

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "light_linear",
                column: "Sort",
                value: 16);

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "light_recessed",
                column: "Sort",
                value: 12);

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "light_wall",
                columns: new[] { "Name", "Sort" },
                values: new object[] { "Wall or vanity light", 13 });

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "other",
                column: "Sort",
                value: 27);

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "panel",
                column: "Sort",
                value: 26);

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
                keyValue: "sensor",
                column: "Sort",
                value: 9);

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "smoke_co",
                column: "Sort",
                value: 19);

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "switch_1p",
                column: "Sort",
                value: 5);

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "switch_3w",
                column: "Sort",
                value: 6);

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "switch_4w",
                column: "Sort",
                value: 7);

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "tv_jack",
                column: "Sort",
                value: 21);

            migrationBuilder.InsertData(
                schema: "takeoff",
                table: "Devices",
                columns: new[] { "Code", "Hint", "Name", "Sort" },
                values: new object[,]
                {
                    { "doorbell", "Button or chime.", "Doorbell", 22 },
                    { "light_pendant", "Hanging fixture.", "Pendant or chandelier", 11 },
                    { "light_stair", "Step or stair light.", "Stair light", 14 },
                    { "receptacle_special", "Floor, USB, isolated-ground, clock or other special outlet. Say what it is in the note.", "Special-purpose receptacle", 4 },
                    { "thermostat", "Marked T in a circle or square.", "Thermostat", 23 }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "doorbell");

            migrationBuilder.DeleteData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "light_pendant");

            migrationBuilder.DeleteData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "light_stair");

            migrationBuilder.DeleteData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "receptacle_special");

            migrationBuilder.DeleteData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "thermostat");

            migrationBuilder.DropColumn(
                name: "Contents",
                schema: "takeoff",
                table: "ReviewLines");

            migrationBuilder.DropColumn(
                name: "Gang",
                schema: "takeoff",
                table: "ReviewLines");

            migrationBuilder.DropColumn(
                name: "Sheet",
                schema: "takeoff",
                table: "ReviewLines");

            migrationBuilder.DropColumn(
                name: "Category",
                schema: "takeoff",
                table: "MaterialLines");

            migrationBuilder.DropColumn(
                name: "DeviceCode",
                schema: "takeoff",
                table: "MaterialLines");

            migrationBuilder.DropColumn(
                name: "EstimateOnly",
                schema: "takeoff",
                table: "MaterialLines");

            migrationBuilder.DropColumn(
                name: "Gang",
                schema: "takeoff",
                table: "MaterialLines");

            migrationBuilder.DropColumn(
                name: "List",
                schema: "takeoff",
                table: "MaterialLines");

            migrationBuilder.DropColumn(
                name: "Note",
                schema: "takeoff",
                table: "MaterialLines");

            migrationBuilder.DropColumn(
                name: "Sort",
                schema: "takeoff",
                table: "MaterialLines");

            migrationBuilder.DropColumn(
                name: "Verify",
                schema: "takeoff",
                table: "MaterialLines");

            migrationBuilder.DropColumn(
                name: "BoxType",
                schema: "takeoff",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "CountApprovedAt",
                schema: "takeoff",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "DeviceStyle",
                schema: "takeoff",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "FixturesBy",
                schema: "takeoff",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "JobAddress",
                schema: "takeoff",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "ListError",
                schema: "takeoff",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "ListModel",
                schema: "takeoff",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "ListNotes",
                schema: "takeoff",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "QuoteDate",
                schema: "takeoff",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "RecessedType",
                schema: "takeoff",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "RoughDate",
                schema: "takeoff",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "SquareFootage",
                schema: "takeoff",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "TrimDate",
                schema: "takeoff",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "WiringMethod",
                schema: "takeoff",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "Contents",
                schema: "takeoff",
                table: "CountLines");

            migrationBuilder.DropColumn(
                name: "Gang",
                schema: "takeoff",
                table: "CountLines");

            migrationBuilder.DropColumn(
                name: "Sheet",
                schema: "takeoff",
                table: "CountLines");

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "data_jack",
                columns: new[] { "Hint", "Sort" },
                values: new object[] { "Marked with a triangle, or D, T.", 17 });

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "dimmer",
                column: "Sort",
                value: 7);

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "disconnect",
                column: "Sort",
                value: 20);

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "equipment",
                column: "Sort",
                value: 19);

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "fan_ceiling",
                column: "Sort",
                value: 14);

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "fan_exhaust",
                column: "Sort",
                value: 15);

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "light_ceiling",
                columns: new[] { "Hint", "Name", "Sort" },
                values: new object[] { "Surface or pendant fixture outlet.", "Ceiling light", 9 });

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "light_exterior",
                columns: new[] { "Hint", "Sort" },
                values: new object[] { "Outdoor wall or soffit light.", 12 });

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "light_linear",
                column: "Sort",
                value: 13);

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "light_recessed",
                column: "Sort",
                value: 10);

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "light_wall",
                columns: new[] { "Name", "Sort" },
                values: new object[] { "Wall light", 11 });

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "other",
                column: "Sort",
                value: 22);

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "panel",
                column: "Sort",
                value: 21);

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "receptacle",
                column: "Hint",
                value: "Standard 120 V receptacle, including split-wired. Count a quad as 2.");

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "sensor",
                column: "Sort",
                value: 8);

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "smoke_co",
                column: "Sort",
                value: 16);

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "switch_1p",
                column: "Sort",
                value: 4);

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "switch_3w",
                column: "Sort",
                value: 5);

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "switch_4w",
                column: "Sort",
                value: 6);

            migrationBuilder.UpdateData(
                schema: "takeoff",
                table: "Devices",
                keyColumn: "Code",
                keyValue: "tv_jack",
                column: "Sort",
                value: 18);

        }
    }
}
