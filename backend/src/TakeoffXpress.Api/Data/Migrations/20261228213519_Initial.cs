using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace TakeoffXpress.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "takeoff");

            migrationBuilder.CreateTable(
                name: "AspNetUsers",
                schema: "takeoff",
                columns: table => new
                {
                    Id = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Role = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    UserName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    NormalizedUserName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    Email = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    NormalizedEmail = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    EmailConfirmed = table.Column<bool>(type: "bit", nullable: false),
                    PasswordHash = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    SecurityStamp = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    PhoneNumber = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    PhoneNumberConfirmed = table.Column<bool>(type: "bit", nullable: false),
                    TwoFactorEnabled = table.Column<bool>(type: "bit", nullable: false),
                    LockoutEnd = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    LockoutEnabled = table.Column<bool>(type: "bit", nullable: false),
                    AccessFailedCount = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUsers", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Devices",
                schema: "takeoff",
                columns: table => new
                {
                    Code = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Hint = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    Sort = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Devices", x => x.Code);
                });

            migrationBuilder.CreateTable(
                name: "Materials",
                schema: "takeoff",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Description = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Unit = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    OrderMultiple = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Materials", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SupplyHouses",
                schema: "takeoff",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Email = table.Column<string>(type: "nvarchar(254)", maxLength: 254, nullable: false),
                    Senders = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    FeePercent = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    CheckerSharePercent = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupplyHouses", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AspNetUserClaims",
                schema: "takeoff",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    ClaimType = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ClaimValue = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUserClaims", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AspNetUserClaims_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalSchema: "takeoff",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AspNetUserLogins",
                schema: "takeoff",
                columns: table => new
                {
                    LoginProvider = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    ProviderKey = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    ProviderDisplayName = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UserId = table.Column<string>(type: "nvarchar(450)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUserLogins", x => new { x.LoginProvider, x.ProviderKey });
                    table.ForeignKey(
                        name: "FK_AspNetUserLogins_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalSchema: "takeoff",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AspNetUserTokens",
                schema: "takeoff",
                columns: table => new
                {
                    UserId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    LoginProvider = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Value = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUserTokens", x => new { x.UserId, x.LoginProvider, x.Name });
                    table.ForeignKey(
                        name: "FK_AspNetUserTokens_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalSchema: "takeoff",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Recipes",
                schema: "takeoff",
                columns: table => new
                {
                    DeviceCode = table.Column<string>(type: "nvarchar(40)", nullable: false),
                    MaterialId = table.Column<int>(type: "int", nullable: false),
                    Quantity = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Recipes", x => new { x.DeviceCode, x.MaterialId });
                    table.ForeignKey(
                        name: "FK_Recipes_Devices_DeviceCode",
                        column: x => x.DeviceCode,
                        principalSchema: "takeoff",
                        principalTable: "Devices",
                        principalColumn: "Code",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Recipes_Materials_MaterialId",
                        column: x => x.MaterialId,
                        principalSchema: "takeoff",
                        principalTable: "Materials",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Jobs",
                schema: "takeoff",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    HoldReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    SupplyHouseId = table.Column<int>(type: "int", nullable: true),
                    ProjectName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ContractorName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    ContractorEmail = table.Column<string>(type: "nvarchar(254)", maxLength: 254, nullable: true),
                    SenderEmail = table.Column<string>(type: "nvarchar(254)", maxLength: 254, nullable: true),
                    Message = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    ExternalId = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    ReceivedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    LeaseUntil = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CountedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CheckersNotifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CheckerId = table.Column<string>(type: "nvarchar(450)", nullable: true),
                    ApprovedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ApprovedWithMissingCounts = table.Column<bool>(type: "bit", nullable: false),
                    Revision = table.Column<int>(type: "int", nullable: false),
                    SupplierSentAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ContractorSentAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    NextSendAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SendError = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    OrderedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    OrderAmount = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: true),
                    FeePercent = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: true),
                    CheckerSharePercent = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: true),
                    Fee = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: true),
                    CheckerFee = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: true),
                    CompanyFee = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: true),
                    FeeReceivedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CheckerPaidAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Jobs", x => x.Id);
                    table.CheckConstraint("CK_Jobs_ApprovedBeforeSent", "([Status] NOT IN ('Approved','Sent','Ordered') AND [SupplierSentAt] IS NULL AND [ContractorSentAt] IS NULL) OR ([ApprovedAt] IS NOT NULL AND [CheckerId] IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_Jobs_AspNetUsers_CheckerId",
                        column: x => x.CheckerId,
                        principalSchema: "takeoff",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Jobs_SupplyHouses_SupplyHouseId",
                        column: x => x.SupplyHouseId,
                        principalSchema: "takeoff",
                        principalTable: "SupplyHouses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CountRuns",
                schema: "takeoff",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    JobId = table.Column<int>(type: "int", nullable: false),
                    Counter = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Model = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Error = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    FinishedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CountRuns", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CountRuns_Jobs_JobId",
                        column: x => x.JobId,
                        principalSchema: "takeoff",
                        principalTable: "Jobs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "JobEvents",
                schema: "takeoff",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    JobId = table.Column<int>(type: "int", nullable: false),
                    At = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Actor = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    Text = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_JobEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_JobEvents_Jobs_JobId",
                        column: x => x.JobId,
                        principalSchema: "takeoff",
                        principalTable: "Jobs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "MaterialLines",
                schema: "takeoff",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    JobId = table.Column<int>(type: "int", nullable: false),
                    MaterialId = table.Column<int>(type: "int", nullable: true),
                    Description = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Unit = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Calculated = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    Override = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MaterialLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MaterialLines_Jobs_JobId",
                        column: x => x.JobId,
                        principalSchema: "takeoff",
                        principalTable: "Jobs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PlanFiles",
                schema: "takeoff",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    JobId = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    Size = table.Column<long>(type: "bigint", nullable: false),
                    StoredName = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlanFiles", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PlanFiles_Jobs_JobId",
                        column: x => x.JobId,
                        principalSchema: "takeoff",
                        principalTable: "Jobs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ReviewLines",
                schema: "takeoff",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    JobId = table.Column<int>(type: "int", nullable: false),
                    Room = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    DeviceCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Quantity = table.Column<int>(type: "int", nullable: true),
                    Flag = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Confirmed = table.Column<bool>(type: "bit", nullable: false),
                    AddedByChecker = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReviewLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ReviewLines_Jobs_JobId",
                        column: x => x.JobId,
                        principalSchema: "takeoff",
                        principalTable: "Jobs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "CountLines",
                schema: "takeoff",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CountRunId = table.Column<int>(type: "int", nullable: false),
                    Room = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    DeviceCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Quantity = table.Column<int>(type: "int", nullable: false),
                    Unsure = table.Column<bool>(type: "bit", nullable: false),
                    Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CountLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CountLines_CountRuns_CountRunId",
                        column: x => x.CountRunId,
                        principalSchema: "takeoff",
                        principalTable: "CountRuns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                schema: "takeoff",
                table: "Devices",
                columns: new[] { "Code", "Hint", "Name", "Sort" },
                values: new object[,]
                {
                    { "data_jack", "Marked with a triangle, or D, T.", "Data or phone outlet", 17 },
                    { "dimmer", "Marked SD or D at a switch.", "Dimmer switch", 7 },
                    { "disconnect", "Outdoor or equipment disconnect.", "Disconnect switch", 20 },
                    { "equipment", "Dishwasher, disposal, furnace, water heater or other direct connection.", "Hard-wired equipment", 19 },
                    { "fan_ceiling", "Paddle fan, with or without light.", "Ceiling fan", 14 },
                    { "fan_exhaust", "Bath or utility exhaust fan.", "Exhaust fan", 15 },
                    { "light_ceiling", "Surface or pendant fixture outlet.", "Ceiling light", 9 },
                    { "light_exterior", "Outdoor wall or soffit light.", "Exterior light", 12 },
                    { "light_linear", "Troffer, strip or fluorescent-style fixture.", "Linear light", 13 },
                    { "light_recessed", "Recessed can or wafer light.", "Recessed light", 10 },
                    { "light_wall", "Indoor sconce or vanity light.", "Wall light", 11 },
                    { "other", "Any electrical item not in this list. Describe it.", "Other", 22 },
                    { "panel", "Main or sub panel.", "Panelboard", 21 },
                    { "receptacle", "Standard 120 V receptacle, including split-wired. Count a quad as 2.", "Duplex receptacle", 0 },
                    { "receptacle_240", "Range, dryer or other 240 V outlet.", "240 V receptacle", 3 },
                    { "receptacle_gfci", "Marked GFI or GFCI, indoors.", "GFCI receptacle", 1 },
                    { "receptacle_wp", "Outdoor receptacle marked WP.", "Weatherproof receptacle", 2 },
                    { "sensor", "Wall or ceiling occupancy or vacancy sensor.", "Occupancy sensor", 8 },
                    { "smoke_co", "Marked SD, CO or SD/CO on a ceiling.", "Smoke or CO alarm", 16 },
                    { "switch_1p", "Marked S.", "Single-pole switch", 4 },
                    { "switch_3w", "Marked S3.", "3-way switch", 5 },
                    { "switch_4w", "Marked S4.", "4-way switch", 6 },
                    { "tv_jack", "Coax outlet, marked TV.", "TV outlet", 18 }
                });

            migrationBuilder.InsertData(
                schema: "takeoff",
                table: "Materials",
                columns: new[] { "Id", "Description", "OrderMultiple", "Unit" },
                values: new object[,]
                {
                    { 1, "Duplex receptacle, 15 A, tamper-resistant", 1m, "ea" },
                    { 2, "GFCI receptacle, 20 A, tamper-resistant", 1m, "ea" },
                    { 3, "GFCI receptacle, 20 A, weather-resistant", 1m, "ea" },
                    { 4, "In-use weatherproof cover, 1-gang", 1m, "ea" },
                    { 5, "Range/dryer receptacle, 240 V (confirm 30 A or 50 A)", 1m, "ea" },
                    { 6, "Switch, single-pole, 15 A", 1m, "ea" },
                    { 7, "Switch, 3-way, 15 A", 1m, "ea" },
                    { 8, "Switch, 4-way, 15 A", 1m, "ea" },
                    { 9, "Dimmer, LED-rated", 1m, "ea" },
                    { 10, "Occupancy sensor", 1m, "ea" },
                    { 11, "Nail-on box, 1-gang", 1m, "ea" },
                    { 12, "Nail-on box, 2-gang", 1m, "ea" },
                    { 13, "Ceiling box, round", 1m, "ea" },
                    { 14, "Fan-rated ceiling box", 1m, "ea" },
                    { 15, "Weatherproof box, 1-gang", 1m, "ea" },
                    { 16, "Receptacle plate, 1-gang", 1m, "ea" },
                    { 17, "Decorator plate, 1-gang", 1m, "ea" },
                    { 18, "Switch plate, 1-gang", 1m, "ea" },
                    { 19, "Recessed LED light", 1m, "ea" },
                    { 20, "Smoke/CO alarm, 120 V with battery backup", 1m, "ea" },
                    { 21, "NM-B cable 14/2 with ground", 250m, "ft" },
                    { 22, "NM-B cable 14/3 with ground", 250m, "ft" },
                    { 23, "NM-B cable 12/2 with ground", 250m, "ft" },
                    { 24, "NM-B cable 10/3 with ground (confirm size)", 25m, "ft" },
                    { 25, "Cat 6 cable", 1000m, "ft" },
                    { 26, "RG-6 coax cable", 500m, "ft" },
                    { 27, "Data jack and plate", 1m, "ea" },
                    { 28, "Coax jack and plate", 1m, "ea" },
                    { 29, "Low-voltage bracket, 1-gang", 1m, "ea" },
                    { 30, "Wire connectors", 100m, "ea" },
                    { 31, "Cable staples", 100m, "ea" },
                    { 32, "Exhaust fan (confirm size)", 1m, "ea" },
                    { 33, "Disconnect switch (confirm rating)", 1m, "ea" },
                    { 34, "Panelboard (confirm size and breakers)", 1m, "ea" },
                    { 35, "Light fixture, ceiling (confirm type)", 1m, "ea" },
                    { 36, "Light fixture, wall (confirm type)", 1m, "ea" },
                    { 37, "Light fixture, exterior (confirm type)", 1m, "ea" },
                    { 38, "Light fixture, linear (confirm type)", 1m, "ea" },
                    { 39, "Ceiling fan (confirm type)", 1m, "ea" }
                });

            migrationBuilder.InsertData(
                schema: "takeoff",
                table: "Recipes",
                columns: new[] { "DeviceCode", "MaterialId", "Quantity" },
                values: new object[,]
                {
                    { "data_jack", 25, 75m },
                    { "data_jack", 27, 1m },
                    { "data_jack", 29, 1m },
                    { "dimmer", 9, 1m },
                    { "dimmer", 11, 1m },
                    { "dimmer", 17, 1m },
                    { "dimmer", 21, 20m },
                    { "dimmer", 30, 3m },
                    { "dimmer", 31, 5m },
                    { "disconnect", 33, 1m },
                    { "equipment", 23, 35m },
                    { "equipment", 30, 3m },
                    { "equipment", 31, 8m },
                    { "fan_ceiling", 14, 1m },
                    { "fan_ceiling", 22, 25m },
                    { "fan_ceiling", 30, 4m },
                    { "fan_ceiling", 31, 6m },
                    { "fan_ceiling", 39, 1m },
                    { "fan_exhaust", 21, 25m },
                    { "fan_exhaust", 30, 3m },
                    { "fan_exhaust", 31, 6m },
                    { "fan_exhaust", 32, 1m },
                    { "light_ceiling", 13, 1m },
                    { "light_ceiling", 21, 20m },
                    { "light_ceiling", 30, 3m },
                    { "light_ceiling", 31, 5m },
                    { "light_ceiling", 35, 1m },
                    { "light_exterior", 13, 1m },
                    { "light_exterior", 21, 30m },
                    { "light_exterior", 30, 3m },
                    { "light_exterior", 31, 6m },
                    { "light_exterior", 37, 1m },
                    { "light_linear", 21, 20m },
                    { "light_linear", 30, 3m },
                    { "light_linear", 31, 5m },
                    { "light_linear", 38, 1m },
                    { "light_recessed", 19, 1m },
                    { "light_recessed", 21, 12m },
                    { "light_recessed", 30, 3m },
                    { "light_recessed", 31, 3m },
                    { "light_wall", 13, 1m },
                    { "light_wall", 21, 20m },
                    { "light_wall", 30, 3m },
                    { "light_wall", 31, 5m },
                    { "light_wall", 36, 1m },
                    { "panel", 34, 1m },
                    { "receptacle", 1, 1m },
                    { "receptacle", 11, 1m },
                    { "receptacle", 16, 1m },
                    { "receptacle", 23, 20m },
                    { "receptacle", 30, 3m },
                    { "receptacle", 31, 5m },
                    { "receptacle_240", 5, 1m },
                    { "receptacle_240", 12, 1m },
                    { "receptacle_240", 24, 40m },
                    { "receptacle_240", 31, 10m },
                    { "receptacle_gfci", 2, 1m },
                    { "receptacle_gfci", 11, 1m },
                    { "receptacle_gfci", 17, 1m },
                    { "receptacle_gfci", 23, 25m },
                    { "receptacle_gfci", 30, 3m },
                    { "receptacle_gfci", 31, 6m },
                    { "receptacle_wp", 3, 1m },
                    { "receptacle_wp", 4, 1m },
                    { "receptacle_wp", 15, 1m },
                    { "receptacle_wp", 23, 30m },
                    { "receptacle_wp", 30, 3m },
                    { "receptacle_wp", 31, 6m },
                    { "sensor", 10, 1m },
                    { "sensor", 11, 1m },
                    { "sensor", 17, 1m },
                    { "sensor", 21, 20m },
                    { "sensor", 30, 3m },
                    { "sensor", 31, 5m },
                    { "smoke_co", 13, 1m },
                    { "smoke_co", 20, 1m },
                    { "smoke_co", 22, 25m },
                    { "smoke_co", 30, 4m },
                    { "smoke_co", 31, 6m },
                    { "switch_1p", 6, 1m },
                    { "switch_1p", 11, 1m },
                    { "switch_1p", 18, 1m },
                    { "switch_1p", 21, 20m },
                    { "switch_1p", 30, 3m },
                    { "switch_1p", 31, 5m },
                    { "switch_3w", 7, 1m },
                    { "switch_3w", 11, 1m },
                    { "switch_3w", 18, 1m },
                    { "switch_3w", 22, 25m },
                    { "switch_3w", 30, 4m },
                    { "switch_3w", 31, 6m },
                    { "switch_4w", 8, 1m },
                    { "switch_4w", 11, 1m },
                    { "switch_4w", 18, 1m },
                    { "switch_4w", 22, 30m },
                    { "switch_4w", 30, 4m },
                    { "switch_4w", 31, 7m },
                    { "tv_jack", 26, 75m },
                    { "tv_jack", 28, 1m },
                    { "tv_jack", 29, 1m }
                });

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUserClaims_UserId",
                schema: "takeoff",
                table: "AspNetUserClaims",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUserLogins_UserId",
                schema: "takeoff",
                table: "AspNetUserLogins",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "EmailIndex",
                schema: "takeoff",
                table: "AspNetUsers",
                column: "NormalizedEmail");

            migrationBuilder.CreateIndex(
                name: "UserNameIndex",
                schema: "takeoff",
                table: "AspNetUsers",
                column: "NormalizedUserName",
                unique: true,
                filter: "[NormalizedUserName] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_CountLines_CountRunId",
                schema: "takeoff",
                table: "CountLines",
                column: "CountRunId");

            migrationBuilder.CreateIndex(
                name: "IX_CountRuns_JobId_Counter",
                schema: "takeoff",
                table: "CountRuns",
                columns: new[] { "JobId", "Counter" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_JobEvents_JobId",
                schema: "takeoff",
                table: "JobEvents",
                column: "JobId");

            migrationBuilder.CreateIndex(
                name: "IX_Jobs_CheckerId",
                schema: "takeoff",
                table: "Jobs",
                column: "CheckerId");

            migrationBuilder.CreateIndex(
                name: "IX_Jobs_ExternalId",
                schema: "takeoff",
                table: "Jobs",
                column: "ExternalId",
                unique: true,
                filter: "[ExternalId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Jobs_Status",
                schema: "takeoff",
                table: "Jobs",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_Jobs_SupplyHouseId",
                schema: "takeoff",
                table: "Jobs",
                column: "SupplyHouseId");

            migrationBuilder.CreateIndex(
                name: "IX_MaterialLines_JobId",
                schema: "takeoff",
                table: "MaterialLines",
                column: "JobId");

            migrationBuilder.CreateIndex(
                name: "IX_PlanFiles_JobId",
                schema: "takeoff",
                table: "PlanFiles",
                column: "JobId");

            migrationBuilder.CreateIndex(
                name: "IX_Recipes_MaterialId",
                schema: "takeoff",
                table: "Recipes",
                column: "MaterialId");

            migrationBuilder.CreateIndex(
                name: "IX_ReviewLines_JobId",
                schema: "takeoff",
                table: "ReviewLines",
                column: "JobId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplyHouses_Name",
                schema: "takeoff",
                table: "SupplyHouses",
                column: "Name",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AspNetUserClaims",
                schema: "takeoff");

            migrationBuilder.DropTable(
                name: "AspNetUserLogins",
                schema: "takeoff");

            migrationBuilder.DropTable(
                name: "AspNetUserTokens",
                schema: "takeoff");

            migrationBuilder.DropTable(
                name: "CountLines",
                schema: "takeoff");

            migrationBuilder.DropTable(
                name: "JobEvents",
                schema: "takeoff");

            migrationBuilder.DropTable(
                name: "MaterialLines",
                schema: "takeoff");

            migrationBuilder.DropTable(
                name: "PlanFiles",
                schema: "takeoff");

            migrationBuilder.DropTable(
                name: "Recipes",
                schema: "takeoff");

            migrationBuilder.DropTable(
                name: "ReviewLines",
                schema: "takeoff");

            migrationBuilder.DropTable(
                name: "CountRuns",
                schema: "takeoff");

            migrationBuilder.DropTable(
                name: "Devices",
                schema: "takeoff");

            migrationBuilder.DropTable(
                name: "Materials",
                schema: "takeoff");

            migrationBuilder.DropTable(
                name: "Jobs",
                schema: "takeoff");

            migrationBuilder.DropTable(
                name: "AspNetUsers",
                schema: "takeoff");

            migrationBuilder.DropTable(
                name: "SupplyHouses",
                schema: "takeoff");
        }
    }
}
