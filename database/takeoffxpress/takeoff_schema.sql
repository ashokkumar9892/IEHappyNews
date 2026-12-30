IF OBJECT_ID(N'[takeoff].[__EFMigrationsHistory]') IS NULL
BEGIN
    IF SCHEMA_ID(N'takeoff') IS NULL EXEC(N'CREATE SCHEMA [takeoff];');
    CREATE TABLE [takeoff].[__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228213519_Initial'
)
BEGIN
    IF SCHEMA_ID(N'takeoff') IS NULL EXEC(N'CREATE SCHEMA [takeoff];');
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228213519_Initial'
)
BEGIN
    CREATE TABLE [takeoff].[AspNetUsers] (
        [Id] nvarchar(450) NOT NULL,
        [Name] nvarchar(100) NOT NULL,
        [Role] nvarchar(20) NOT NULL,
        [IsActive] bit NOT NULL,
        [UserName] nvarchar(256) NULL,
        [NormalizedUserName] nvarchar(256) NULL,
        [Email] nvarchar(256) NULL,
        [NormalizedEmail] nvarchar(256) NULL,
        [EmailConfirmed] bit NOT NULL,
        [PasswordHash] nvarchar(max) NULL,
        [SecurityStamp] nvarchar(max) NULL,
        [ConcurrencyStamp] nvarchar(max) NULL,
        [PhoneNumber] nvarchar(max) NULL,
        [PhoneNumberConfirmed] bit NOT NULL,
        [TwoFactorEnabled] bit NOT NULL,
        [LockoutEnd] datetimeoffset NULL,
        [LockoutEnabled] bit NOT NULL,
        [AccessFailedCount] int NOT NULL,
        CONSTRAINT [PK_AspNetUsers] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228213519_Initial'
)
BEGIN
    CREATE TABLE [takeoff].[Devices] (
        [Code] nvarchar(40) NOT NULL,
        [Name] nvarchar(80) NOT NULL,
        [Hint] nvarchar(300) NOT NULL,
        [Sort] int NOT NULL,
        CONSTRAINT [PK_Devices] PRIMARY KEY ([Code])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228213519_Initial'
)
BEGIN
    CREATE TABLE [takeoff].[Materials] (
        [Id] int NOT NULL IDENTITY,
        [Description] nvarchar(200) NOT NULL,
        [Unit] nvarchar(10) NOT NULL,
        [OrderMultiple] decimal(12,2) NOT NULL,
        CONSTRAINT [PK_Materials] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228213519_Initial'
)
BEGIN
    CREATE TABLE [takeoff].[SupplyHouses] (
        [Id] int NOT NULL IDENTITY,
        [Name] nvarchar(150) NOT NULL,
        [Email] nvarchar(254) NOT NULL,
        [Senders] nvarchar(2000) NOT NULL,
        [FeePercent] decimal(12,2) NOT NULL,
        [CheckerSharePercent] decimal(12,2) NOT NULL,
        [IsActive] bit NOT NULL,
        CONSTRAINT [PK_SupplyHouses] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228213519_Initial'
)
BEGIN
    CREATE TABLE [takeoff].[AspNetUserClaims] (
        [Id] int NOT NULL IDENTITY,
        [UserId] nvarchar(450) NOT NULL,
        [ClaimType] nvarchar(max) NULL,
        [ClaimValue] nvarchar(max) NULL,
        CONSTRAINT [PK_AspNetUserClaims] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AspNetUserClaims_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [takeoff].[AspNetUsers] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228213519_Initial'
)
BEGIN
    CREATE TABLE [takeoff].[AspNetUserLogins] (
        [LoginProvider] nvarchar(450) NOT NULL,
        [ProviderKey] nvarchar(450) NOT NULL,
        [ProviderDisplayName] nvarchar(max) NULL,
        [UserId] nvarchar(450) NOT NULL,
        CONSTRAINT [PK_AspNetUserLogins] PRIMARY KEY ([LoginProvider], [ProviderKey]),
        CONSTRAINT [FK_AspNetUserLogins_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [takeoff].[AspNetUsers] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228213519_Initial'
)
BEGIN
    CREATE TABLE [takeoff].[AspNetUserTokens] (
        [UserId] nvarchar(450) NOT NULL,
        [LoginProvider] nvarchar(450) NOT NULL,
        [Name] nvarchar(450) NOT NULL,
        [Value] nvarchar(max) NULL,
        CONSTRAINT [PK_AspNetUserTokens] PRIMARY KEY ([UserId], [LoginProvider], [Name]),
        CONSTRAINT [FK_AspNetUserTokens_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [takeoff].[AspNetUsers] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228213519_Initial'
)
BEGIN
    CREATE TABLE [takeoff].[Recipes] (
        [DeviceCode] nvarchar(40) NOT NULL,
        [MaterialId] int NOT NULL,
        [Quantity] decimal(12,2) NOT NULL,
        CONSTRAINT [PK_Recipes] PRIMARY KEY ([DeviceCode], [MaterialId]),
        CONSTRAINT [FK_Recipes_Devices_DeviceCode] FOREIGN KEY ([DeviceCode]) REFERENCES [takeoff].[Devices] ([Code]) ON DELETE CASCADE,
        CONSTRAINT [FK_Recipes_Materials_MaterialId] FOREIGN KEY ([MaterialId]) REFERENCES [takeoff].[Materials] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228213519_Initial'
)
BEGIN
    CREATE TABLE [takeoff].[Jobs] (
        [Id] int NOT NULL IDENTITY,
        [Status] nvarchar(20) NOT NULL,
        [HoldReason] nvarchar(500) NULL,
        [SupplyHouseId] int NULL,
        [ProjectName] nvarchar(200) NOT NULL,
        [ContractorName] nvarchar(150) NULL,
        [ContractorEmail] nvarchar(254) NULL,
        [SenderEmail] nvarchar(254) NULL,
        [Message] nvarchar(4000) NULL,
        [ExternalId] nvarchar(200) NULL,
        [ReceivedAt] datetime2 NOT NULL,
        [LeaseUntil] datetime2 NULL,
        [CountedAt] datetime2 NULL,
        [CheckersNotifiedAt] datetime2 NULL,
        [CheckerId] nvarchar(450) NULL,
        [ApprovedAt] datetime2 NULL,
        [ApprovedWithMissingCounts] bit NOT NULL,
        [Revision] int NOT NULL,
        [SupplierSentAt] datetime2 NULL,
        [ContractorSentAt] datetime2 NULL,
        [NextSendAt] datetime2 NULL,
        [SendError] nvarchar(500) NULL,
        [OrderedAt] datetime2 NULL,
        [OrderAmount] decimal(12,2) NULL,
        [FeePercent] decimal(12,2) NULL,
        [CheckerSharePercent] decimal(12,2) NULL,
        [Fee] decimal(12,2) NULL,
        [CheckerFee] decimal(12,2) NULL,
        [CompanyFee] decimal(12,2) NULL,
        [FeeReceivedAt] datetime2 NULL,
        [CheckerPaidAt] datetime2 NULL,
        [UpdatedAt] datetime2 NOT NULL,
        [Version] rowversion NOT NULL,
        CONSTRAINT [PK_Jobs] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Jobs_ApprovedBeforeSent] CHECK (([Status] NOT IN ('Approved','Sent','Ordered') AND [SupplierSentAt] IS NULL AND [ContractorSentAt] IS NULL) OR ([ApprovedAt] IS NOT NULL AND [CheckerId] IS NOT NULL)),
        CONSTRAINT [FK_Jobs_AspNetUsers_CheckerId] FOREIGN KEY ([CheckerId]) REFERENCES [takeoff].[AspNetUsers] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Jobs_SupplyHouses_SupplyHouseId] FOREIGN KEY ([SupplyHouseId]) REFERENCES [takeoff].[SupplyHouses] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228213519_Initial'
)
BEGIN
    CREATE TABLE [takeoff].[CountRuns] (
        [Id] int NOT NULL IDENTITY,
        [JobId] int NOT NULL,
        [Counter] nvarchar(30) NOT NULL,
        [Model] nvarchar(100) NULL,
        [Status] nvarchar(20) NOT NULL,
        [Error] nvarchar(500) NULL,
        [Notes] nvarchar(4000) NULL,
        [FinishedAt] datetime2 NULL,
        CONSTRAINT [PK_CountRuns] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_CountRuns_Jobs_JobId] FOREIGN KEY ([JobId]) REFERENCES [takeoff].[Jobs] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228213519_Initial'
)
BEGIN
    CREATE TABLE [takeoff].[JobEvents] (
        [Id] int NOT NULL IDENTITY,
        [JobId] int NOT NULL,
        [At] datetime2 NOT NULL,
        [Actor] nvarchar(256) NOT NULL,
        [Text] nvarchar(1000) NOT NULL,
        CONSTRAINT [PK_JobEvents] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_JobEvents_Jobs_JobId] FOREIGN KEY ([JobId]) REFERENCES [takeoff].[Jobs] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228213519_Initial'
)
BEGIN
    CREATE TABLE [takeoff].[MaterialLines] (
        [Id] int NOT NULL IDENTITY,
        [JobId] int NOT NULL,
        [MaterialId] int NULL,
        [Description] nvarchar(200) NOT NULL,
        [Unit] nvarchar(10) NOT NULL,
        [Calculated] decimal(12,2) NOT NULL,
        [Override] decimal(12,2) NULL,
        CONSTRAINT [PK_MaterialLines] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_MaterialLines_Jobs_JobId] FOREIGN KEY ([JobId]) REFERENCES [takeoff].[Jobs] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228213519_Initial'
)
BEGIN
    CREATE TABLE [takeoff].[PlanFiles] (
        [Id] int NOT NULL IDENTITY,
        [JobId] int NOT NULL,
        [Name] nvarchar(255) NOT NULL,
        [Size] bigint NOT NULL,
        [StoredName] nvarchar(64) NOT NULL,
        CONSTRAINT [PK_PlanFiles] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_PlanFiles_Jobs_JobId] FOREIGN KEY ([JobId]) REFERENCES [takeoff].[Jobs] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228213519_Initial'
)
BEGIN
    CREATE TABLE [takeoff].[ReviewLines] (
        [Id] int NOT NULL IDENTITY,
        [JobId] int NOT NULL,
        [Room] nvarchar(120) NOT NULL,
        [DeviceCode] nvarchar(40) NOT NULL,
        [Description] nvarchar(200) NOT NULL,
        [Quantity] int NULL,
        [Flag] nvarchar(1000) NULL,
        [Confirmed] bit NOT NULL,
        [AddedByChecker] bit NOT NULL,
        CONSTRAINT [PK_ReviewLines] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ReviewLines_Jobs_JobId] FOREIGN KEY ([JobId]) REFERENCES [takeoff].[Jobs] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228213519_Initial'
)
BEGIN
    CREATE TABLE [takeoff].[CountLines] (
        [Id] int NOT NULL IDENTITY,
        [CountRunId] int NOT NULL,
        [Room] nvarchar(120) NOT NULL,
        [DeviceCode] nvarchar(40) NOT NULL,
        [Description] nvarchar(200) NOT NULL,
        [Quantity] int NOT NULL,
        [Unsure] bit NOT NULL,
        [Note] nvarchar(500) NULL,
        CONSTRAINT [PK_CountLines] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_CountLines_CountRuns_CountRunId] FOREIGN KEY ([CountRunId]) REFERENCES [takeoff].[CountRuns] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228213519_Initial'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Code', N'Hint', N'Name', N'Sort') AND [object_id] = OBJECT_ID(N'[takeoff].[Devices]'))
        SET IDENTITY_INSERT [takeoff].[Devices] ON;
    EXEC(N'INSERT INTO [takeoff].[Devices] ([Code], [Hint], [Name], [Sort])
    VALUES (N''data_jack'', N''Marked with a triangle, or D, T.'', N''Data or phone outlet'', 17),
    (N''dimmer'', N''Marked SD or D at a switch.'', N''Dimmer switch'', 7),
    (N''disconnect'', N''Outdoor or equipment disconnect.'', N''Disconnect switch'', 20),
    (N''equipment'', N''Dishwasher, disposal, furnace, water heater or other direct connection.'', N''Hard-wired equipment'', 19),
    (N''fan_ceiling'', N''Paddle fan, with or without light.'', N''Ceiling fan'', 14),
    (N''fan_exhaust'', N''Bath or utility exhaust fan.'', N''Exhaust fan'', 15),
    (N''light_ceiling'', N''Surface or pendant fixture outlet.'', N''Ceiling light'', 9),
    (N''light_exterior'', N''Outdoor wall or soffit light.'', N''Exterior light'', 12),
    (N''light_linear'', N''Troffer, strip or fluorescent-style fixture.'', N''Linear light'', 13),
    (N''light_recessed'', N''Recessed can or wafer light.'', N''Recessed light'', 10),
    (N''light_wall'', N''Indoor sconce or vanity light.'', N''Wall light'', 11),
    (N''other'', N''Any electrical item not in this list. Describe it.'', N''Other'', 22),
    (N''panel'', N''Main or sub panel.'', N''Panelboard'', 21),
    (N''receptacle'', N''Standard 120 V receptacle, including split-wired. Count a quad as 2.'', N''Duplex receptacle'', 0),
    (N''receptacle_240'', N''Range, dryer or other 240 V outlet.'', N''240 V receptacle'', 3),
    (N''receptacle_gfci'', N''Marked GFI or GFCI, indoors.'', N''GFCI receptacle'', 1),
    (N''receptacle_wp'', N''Outdoor receptacle marked WP.'', N''Weatherproof receptacle'', 2),
    (N''sensor'', N''Wall or ceiling occupancy or vacancy sensor.'', N''Occupancy sensor'', 8),
    (N''smoke_co'', N''Marked SD, CO or SD/CO on a ceiling.'', N''Smoke or CO alarm'', 16),
    (N''switch_1p'', N''Marked S.'', N''Single-pole switch'', 4),
    (N''switch_3w'', N''Marked S3.'', N''3-way switch'', 5),
    (N''switch_4w'', N''Marked S4.'', N''4-way switch'', 6),
    (N''tv_jack'', N''Coax outlet, marked TV.'', N''TV outlet'', 18)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Code', N'Hint', N'Name', N'Sort') AND [object_id] = OBJECT_ID(N'[takeoff].[Devices]'))
        SET IDENTITY_INSERT [takeoff].[Devices] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228213519_Initial'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Description', N'OrderMultiple', N'Unit') AND [object_id] = OBJECT_ID(N'[takeoff].[Materials]'))
        SET IDENTITY_INSERT [takeoff].[Materials] ON;
    EXEC(N'INSERT INTO [takeoff].[Materials] ([Id], [Description], [OrderMultiple], [Unit])
    VALUES (1, N''Duplex receptacle, 15 A, tamper-resistant'', 1.0, N''ea''),
    (2, N''GFCI receptacle, 20 A, tamper-resistant'', 1.0, N''ea''),
    (3, N''GFCI receptacle, 20 A, weather-resistant'', 1.0, N''ea''),
    (4, N''In-use weatherproof cover, 1-gang'', 1.0, N''ea''),
    (5, N''Range/dryer receptacle, 240 V (confirm 30 A or 50 A)'', 1.0, N''ea''),
    (6, N''Switch, single-pole, 15 A'', 1.0, N''ea''),
    (7, N''Switch, 3-way, 15 A'', 1.0, N''ea''),
    (8, N''Switch, 4-way, 15 A'', 1.0, N''ea''),
    (9, N''Dimmer, LED-rated'', 1.0, N''ea''),
    (10, N''Occupancy sensor'', 1.0, N''ea''),
    (11, N''Nail-on box, 1-gang'', 1.0, N''ea''),
    (12, N''Nail-on box, 2-gang'', 1.0, N''ea''),
    (13, N''Ceiling box, round'', 1.0, N''ea''),
    (14, N''Fan-rated ceiling box'', 1.0, N''ea''),
    (15, N''Weatherproof box, 1-gang'', 1.0, N''ea''),
    (16, N''Receptacle plate, 1-gang'', 1.0, N''ea''),
    (17, N''Decorator plate, 1-gang'', 1.0, N''ea''),
    (18, N''Switch plate, 1-gang'', 1.0, N''ea''),
    (19, N''Recessed LED light'', 1.0, N''ea''),
    (20, N''Smoke/CO alarm, 120 V with battery backup'', 1.0, N''ea''),
    (21, N''NM-B cable 14/2 with ground'', 250.0, N''ft''),
    (22, N''NM-B cable 14/3 with ground'', 250.0, N''ft''),
    (23, N''NM-B cable 12/2 with ground'', 250.0, N''ft''),
    (24, N''NM-B cable 10/3 with ground (confirm size)'', 25.0, N''ft''),
    (25, N''Cat 6 cable'', 1000.0, N''ft''),
    (26, N''RG-6 coax cable'', 500.0, N''ft''),
    (27, N''Data jack and plate'', 1.0, N''ea''),
    (28, N''Coax jack and plate'', 1.0, N''ea''),
    (29, N''Low-voltage bracket, 1-gang'', 1.0, N''ea''),
    (30, N''Wire connectors'', 100.0, N''ea''),
    (31, N''Cable staples'', 100.0, N''ea''),
    (32, N''Exhaust fan (confirm size)'', 1.0, N''ea''),
    (33, N''Disconnect switch (confirm rating)'', 1.0, N''ea''),
    (34, N''Panelboard (confirm size and breakers)'', 1.0, N''ea''),
    (35, N''Light fixture, ceiling (confirm type)'', 1.0, N''ea''),
    (36, N''Light fixture, wall (confirm type)'', 1.0, N''ea''),
    (37, N''Light fixture, exterior (confirm type)'', 1.0, N''ea''),
    (38, N''Light fixture, linear (confirm type)'', 1.0, N''ea''),
    (39, N''Ceiling fan (confirm type)'', 1.0, N''ea'')');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Description', N'OrderMultiple', N'Unit') AND [object_id] = OBJECT_ID(N'[takeoff].[Materials]'))
        SET IDENTITY_INSERT [takeoff].[Materials] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228213519_Initial'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'DeviceCode', N'MaterialId', N'Quantity') AND [object_id] = OBJECT_ID(N'[takeoff].[Recipes]'))
        SET IDENTITY_INSERT [takeoff].[Recipes] ON;
    EXEC(N'INSERT INTO [takeoff].[Recipes] ([DeviceCode], [MaterialId], [Quantity])
    VALUES (N''data_jack'', 25, 75.0),
    (N''data_jack'', 27, 1.0),
    (N''data_jack'', 29, 1.0),
    (N''dimmer'', 9, 1.0),
    (N''dimmer'', 11, 1.0),
    (N''dimmer'', 17, 1.0),
    (N''dimmer'', 21, 20.0),
    (N''dimmer'', 30, 3.0),
    (N''dimmer'', 31, 5.0),
    (N''disconnect'', 33, 1.0),
    (N''equipment'', 23, 35.0),
    (N''equipment'', 30, 3.0),
    (N''equipment'', 31, 8.0),
    (N''fan_ceiling'', 14, 1.0),
    (N''fan_ceiling'', 22, 25.0),
    (N''fan_ceiling'', 30, 4.0),
    (N''fan_ceiling'', 31, 6.0),
    (N''fan_ceiling'', 39, 1.0),
    (N''fan_exhaust'', 21, 25.0),
    (N''fan_exhaust'', 30, 3.0),
    (N''fan_exhaust'', 31, 6.0),
    (N''fan_exhaust'', 32, 1.0),
    (N''light_ceiling'', 13, 1.0),
    (N''light_ceiling'', 21, 20.0),
    (N''light_ceiling'', 30, 3.0),
    (N''light_ceiling'', 31, 5.0),
    (N''light_ceiling'', 35, 1.0),
    (N''light_exterior'', 13, 1.0),
    (N''light_exterior'', 21, 30.0),
    (N''light_exterior'', 30, 3.0),
    (N''light_exterior'', 31, 6.0),
    (N''light_exterior'', 37, 1.0),
    (N''light_linear'', 21, 20.0),
    (N''light_linear'', 30, 3.0),
    (N''light_linear'', 31, 5.0),
    (N''light_linear'', 38, 1.0),
    (N''light_recessed'', 19, 1.0),
    (N''light_recessed'', 21, 12.0),
    (N''light_recessed'', 30, 3.0),
    (N''light_recessed'', 31, 3.0),
    (N''light_wall'', 13, 1.0),
    (N''light_wall'', 21, 20.0);
    INSERT INTO [takeoff].[Recipes] ([DeviceCode], [MaterialId], [Quantity])
    VALUES (N''light_wall'', 30, 3.0),
    (N''light_wall'', 31, 5.0),
    (N''light_wall'', 36, 1.0),
    (N''panel'', 34, 1.0),
    (N''receptacle'', 1, 1.0),
    (N''receptacle'', 11, 1.0),
    (N''receptacle'', 16, 1.0),
    (N''receptacle'', 23, 20.0),
    (N''receptacle'', 30, 3.0),
    (N''receptacle'', 31, 5.0),
    (N''receptacle_240'', 5, 1.0),
    (N''receptacle_240'', 12, 1.0),
    (N''receptacle_240'', 24, 40.0),
    (N''receptacle_240'', 31, 10.0),
    (N''receptacle_gfci'', 2, 1.0),
    (N''receptacle_gfci'', 11, 1.0),
    (N''receptacle_gfci'', 17, 1.0),
    (N''receptacle_gfci'', 23, 25.0),
    (N''receptacle_gfci'', 30, 3.0),
    (N''receptacle_gfci'', 31, 6.0),
    (N''receptacle_wp'', 3, 1.0),
    (N''receptacle_wp'', 4, 1.0),
    (N''receptacle_wp'', 15, 1.0),
    (N''receptacle_wp'', 23, 30.0),
    (N''receptacle_wp'', 30, 3.0),
    (N''receptacle_wp'', 31, 6.0),
    (N''sensor'', 10, 1.0),
    (N''sensor'', 11, 1.0),
    (N''sensor'', 17, 1.0),
    (N''sensor'', 21, 20.0),
    (N''sensor'', 30, 3.0),
    (N''sensor'', 31, 5.0),
    (N''smoke_co'', 13, 1.0),
    (N''smoke_co'', 20, 1.0),
    (N''smoke_co'', 22, 25.0),
    (N''smoke_co'', 30, 4.0),
    (N''smoke_co'', 31, 6.0),
    (N''switch_1p'', 6, 1.0),
    (N''switch_1p'', 11, 1.0),
    (N''switch_1p'', 18, 1.0),
    (N''switch_1p'', 21, 20.0),
    (N''switch_1p'', 30, 3.0);
    INSERT INTO [takeoff].[Recipes] ([DeviceCode], [MaterialId], [Quantity])
    VALUES (N''switch_1p'', 31, 5.0),
    (N''switch_3w'', 7, 1.0),
    (N''switch_3w'', 11, 1.0),
    (N''switch_3w'', 18, 1.0),
    (N''switch_3w'', 22, 25.0),
    (N''switch_3w'', 30, 4.0),
    (N''switch_3w'', 31, 6.0),
    (N''switch_4w'', 8, 1.0),
    (N''switch_4w'', 11, 1.0),
    (N''switch_4w'', 18, 1.0),
    (N''switch_4w'', 22, 30.0),
    (N''switch_4w'', 30, 4.0),
    (N''switch_4w'', 31, 7.0),
    (N''tv_jack'', 26, 75.0),
    (N''tv_jack'', 28, 1.0),
    (N''tv_jack'', 29, 1.0)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'DeviceCode', N'MaterialId', N'Quantity') AND [object_id] = OBJECT_ID(N'[takeoff].[Recipes]'))
        SET IDENTITY_INSERT [takeoff].[Recipes] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228213519_Initial'
)
BEGIN
    CREATE INDEX [IX_AspNetUserClaims_UserId] ON [takeoff].[AspNetUserClaims] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228213519_Initial'
)
BEGIN
    CREATE INDEX [IX_AspNetUserLogins_UserId] ON [takeoff].[AspNetUserLogins] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228213519_Initial'
)
BEGIN
    CREATE INDEX [EmailIndex] ON [takeoff].[AspNetUsers] ([NormalizedEmail]);
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228213519_Initial'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UserNameIndex] ON [takeoff].[AspNetUsers] ([NormalizedUserName]) WHERE [NormalizedUserName] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228213519_Initial'
)
BEGIN
    CREATE INDEX [IX_CountLines_CountRunId] ON [takeoff].[CountLines] ([CountRunId]);
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228213519_Initial'
)
BEGIN
    CREATE UNIQUE INDEX [IX_CountRuns_JobId_Counter] ON [takeoff].[CountRuns] ([JobId], [Counter]);
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228213519_Initial'
)
BEGIN
    CREATE INDEX [IX_JobEvents_JobId] ON [takeoff].[JobEvents] ([JobId]);
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228213519_Initial'
)
BEGIN
    CREATE INDEX [IX_Jobs_CheckerId] ON [takeoff].[Jobs] ([CheckerId]);
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228213519_Initial'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Jobs_ExternalId] ON [takeoff].[Jobs] ([ExternalId]) WHERE [ExternalId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228213519_Initial'
)
BEGIN
    CREATE INDEX [IX_Jobs_Status] ON [takeoff].[Jobs] ([Status]);
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228213519_Initial'
)
BEGIN
    CREATE INDEX [IX_Jobs_SupplyHouseId] ON [takeoff].[Jobs] ([SupplyHouseId]);
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228213519_Initial'
)
BEGIN
    CREATE INDEX [IX_MaterialLines_JobId] ON [takeoff].[MaterialLines] ([JobId]);
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228213519_Initial'
)
BEGIN
    CREATE INDEX [IX_PlanFiles_JobId] ON [takeoff].[PlanFiles] ([JobId]);
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228213519_Initial'
)
BEGIN
    CREATE INDEX [IX_Recipes_MaterialId] ON [takeoff].[Recipes] ([MaterialId]);
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228213519_Initial'
)
BEGIN
    CREATE INDEX [IX_ReviewLines_JobId] ON [takeoff].[ReviewLines] ([JobId]);
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228213519_Initial'
)
BEGIN
    CREATE UNIQUE INDEX [IX_SupplyHouses_Name] ON [takeoff].[SupplyHouses] ([Name]);
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228213519_Initial'
)
BEGIN
    INSERT INTO [takeoff].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261228213519_Initial', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229194359_BoxesAndLists'
)
BEGIN
    ALTER TABLE [takeoff].[ReviewLines] ADD [Contents] nvarchar(400) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229194359_BoxesAndLists'
)
BEGIN
    ALTER TABLE [takeoff].[ReviewLines] ADD [Gang] int NOT NULL DEFAULT 0;
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229194359_BoxesAndLists'
)
BEGIN
    ALTER TABLE [takeoff].[ReviewLines] ADD [Sheet] nvarchar(60) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229194359_BoxesAndLists'
)
BEGIN
    ALTER TABLE [takeoff].[MaterialLines] ADD [Category] nvarchar(20) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229194359_BoxesAndLists'
)
BEGIN
    ALTER TABLE [takeoff].[MaterialLines] ADD [DeviceCode] nvarchar(40) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229194359_BoxesAndLists'
)
BEGIN
    ALTER TABLE [takeoff].[MaterialLines] ADD [EstimateOnly] bit NOT NULL DEFAULT CAST(0 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229194359_BoxesAndLists'
)
BEGIN
    ALTER TABLE [takeoff].[MaterialLines] ADD [Gang] int NOT NULL DEFAULT 0;
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229194359_BoxesAndLists'
)
BEGIN
    ALTER TABLE [takeoff].[MaterialLines] ADD [List] nvarchar(10) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229194359_BoxesAndLists'
)
BEGIN
    ALTER TABLE [takeoff].[MaterialLines] ADD [Note] nvarchar(300) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229194359_BoxesAndLists'
)
BEGIN
    ALTER TABLE [takeoff].[MaterialLines] ADD [Sort] int NOT NULL DEFAULT 0;
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229194359_BoxesAndLists'
)
BEGIN
    ALTER TABLE [takeoff].[MaterialLines] ADD [Verify] bit NOT NULL DEFAULT CAST(0 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229194359_BoxesAndLists'
)
BEGIN
    ALTER TABLE [takeoff].[Jobs] ADD [BoxType] nvarchar(150) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229194359_BoxesAndLists'
)
BEGIN
    ALTER TABLE [takeoff].[Jobs] ADD [CountApprovedAt] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229194359_BoxesAndLists'
)
BEGIN
    ALTER TABLE [takeoff].[Jobs] ADD [DeviceStyle] nvarchar(150) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229194359_BoxesAndLists'
)
BEGIN
    ALTER TABLE [takeoff].[Jobs] ADD [FixturesBy] nvarchar(150) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229194359_BoxesAndLists'
)
BEGIN
    ALTER TABLE [takeoff].[Jobs] ADD [JobAddress] nvarchar(300) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229194359_BoxesAndLists'
)
BEGIN
    ALTER TABLE [takeoff].[Jobs] ADD [ListError] nvarchar(500) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229194359_BoxesAndLists'
)
BEGIN
    ALTER TABLE [takeoff].[Jobs] ADD [ListModel] nvarchar(150) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229194359_BoxesAndLists'
)
BEGIN
    ALTER TABLE [takeoff].[Jobs] ADD [ListNotes] nvarchar(4000) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229194359_BoxesAndLists'
)
BEGIN
    ALTER TABLE [takeoff].[Jobs] ADD [QuoteDate] date NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229194359_BoxesAndLists'
)
BEGIN
    ALTER TABLE [takeoff].[Jobs] ADD [RecessedType] nvarchar(150) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229194359_BoxesAndLists'
)
BEGIN
    ALTER TABLE [takeoff].[Jobs] ADD [RoughDate] date NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229194359_BoxesAndLists'
)
BEGIN
    ALTER TABLE [takeoff].[Jobs] ADD [SquareFootage] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229194359_BoxesAndLists'
)
BEGIN
    ALTER TABLE [takeoff].[Jobs] ADD [TrimDate] date NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229194359_BoxesAndLists'
)
BEGIN
    ALTER TABLE [takeoff].[Jobs] ADD [WiringMethod] nvarchar(150) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229194359_BoxesAndLists'
)
BEGIN
    ALTER TABLE [takeoff].[CountLines] ADD [Contents] nvarchar(400) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229194359_BoxesAndLists'
)
BEGIN
    ALTER TABLE [takeoff].[CountLines] ADD [Gang] int NOT NULL DEFAULT 0;
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229194359_BoxesAndLists'
)
BEGIN
    ALTER TABLE [takeoff].[CountLines] ADD [Sheet] nvarchar(60) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229194359_BoxesAndLists'
)
BEGIN
    EXEC(N'UPDATE [takeoff].[Devices] SET [Hint] = N''Marked with a triangle, or D.'', [Sort] = 20
    WHERE [Code] = N''data_jack'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229194359_BoxesAndLists'
)
BEGIN
    EXEC(N'UPDATE [takeoff].[Devices] SET [Sort] = 8
    WHERE [Code] = N''dimmer'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229194359_BoxesAndLists'
)
BEGIN
    EXEC(N'UPDATE [takeoff].[Devices] SET [Sort] = 25
    WHERE [Code] = N''disconnect'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229194359_BoxesAndLists'
)
BEGIN
    EXEC(N'UPDATE [takeoff].[Devices] SET [Sort] = 24
    WHERE [Code] = N''equipment'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229194359_BoxesAndLists'
)
BEGIN
    EXEC(N'UPDATE [takeoff].[Devices] SET [Sort] = 17
    WHERE [Code] = N''fan_ceiling'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229194359_BoxesAndLists'
)
BEGIN
    EXEC(N'UPDATE [takeoff].[Devices] SET [Sort] = 18
    WHERE [Code] = N''fan_exhaust'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229194359_BoxesAndLists'
)
BEGIN
    EXEC(N'UPDATE [takeoff].[Devices] SET [Hint] = N''Surface-mounted ceiling fixture.'', [Name] = N''Surface light'', [Sort] = 10
    WHERE [Code] = N''light_ceiling'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229194359_BoxesAndLists'
)
BEGIN
    EXEC(N'UPDATE [takeoff].[Devices] SET [Hint] = N''Outdoor wall or soffit light. A plain WP circle without receptacle bars is usually this.'', [Sort] = 15
    WHERE [Code] = N''light_exterior'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229194359_BoxesAndLists'
)
BEGIN
    EXEC(N'UPDATE [takeoff].[Devices] SET [Sort] = 16
    WHERE [Code] = N''light_linear'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229194359_BoxesAndLists'
)
BEGIN
    EXEC(N'UPDATE [takeoff].[Devices] SET [Sort] = 12
    WHERE [Code] = N''light_recessed'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229194359_BoxesAndLists'
)
BEGIN
    EXEC(N'UPDATE [takeoff].[Devices] SET [Name] = N''Wall or vanity light'', [Sort] = 13
    WHERE [Code] = N''light_wall'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229194359_BoxesAndLists'
)
BEGIN
    EXEC(N'UPDATE [takeoff].[Devices] SET [Sort] = 27
    WHERE [Code] = N''other'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229194359_BoxesAndLists'
)
BEGIN
    EXEC(N'UPDATE [takeoff].[Devices] SET [Sort] = 26
    WHERE [Code] = N''panel'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229194359_BoxesAndLists'
)
BEGIN
    EXEC(N'UPDATE [takeoff].[Devices] SET [Hint] = N''Standard 120 V receptacle, including split-wired. A quad is a 2-gang box with 2.''
    WHERE [Code] = N''receptacle'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229194359_BoxesAndLists'
)
BEGIN
    EXEC(N'UPDATE [takeoff].[Devices] SET [Sort] = 9
    WHERE [Code] = N''sensor'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229194359_BoxesAndLists'
)
BEGIN
    EXEC(N'UPDATE [takeoff].[Devices] SET [Sort] = 19
    WHERE [Code] = N''smoke_co'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229194359_BoxesAndLists'
)
BEGIN
    EXEC(N'UPDATE [takeoff].[Devices] SET [Sort] = 5
    WHERE [Code] = N''switch_1p'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229194359_BoxesAndLists'
)
BEGIN
    EXEC(N'UPDATE [takeoff].[Devices] SET [Sort] = 6
    WHERE [Code] = N''switch_3w'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229194359_BoxesAndLists'
)
BEGIN
    EXEC(N'UPDATE [takeoff].[Devices] SET [Sort] = 7
    WHERE [Code] = N''switch_4w'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229194359_BoxesAndLists'
)
BEGIN
    EXEC(N'UPDATE [takeoff].[Devices] SET [Sort] = 21
    WHERE [Code] = N''tv_jack'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229194359_BoxesAndLists'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Code', N'Hint', N'Name', N'Sort') AND [object_id] = OBJECT_ID(N'[takeoff].[Devices]'))
        SET IDENTITY_INSERT [takeoff].[Devices] ON;
    EXEC(N'INSERT INTO [takeoff].[Devices] ([Code], [Hint], [Name], [Sort])
    VALUES (N''doorbell'', N''Button or chime.'', N''Doorbell'', 22),
    (N''light_pendant'', N''Hanging fixture.'', N''Pendant or chandelier'', 11),
    (N''light_stair'', N''Step or stair light.'', N''Stair light'', 14),
    (N''receptacle_special'', N''Floor, USB, isolated-ground, clock or other special outlet. Say what it is in the note.'', N''Special-purpose receptacle'', 4),
    (N''thermostat'', N''Marked T in a circle or square.'', N''Thermostat'', 23)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Code', N'Hint', N'Name', N'Sort') AND [object_id] = OBJECT_ID(N'[takeoff].[Devices]'))
        SET IDENTITY_INSERT [takeoff].[Devices] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229194359_BoxesAndLists'
)
BEGIN
    INSERT INTO [takeoff].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261229194359_BoxesAndLists', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229234926_WholeHouseCount'
)
BEGIN
    ALTER TABLE [takeoff].[MaterialLines] ADD [Feet] decimal(12,2) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229234926_WholeHouseCount'
)
BEGIN
    ALTER TABLE [takeoff].[MaterialLines] ADD [PanelCounts] nvarchar(60) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229234926_WholeHouseCount'
)
BEGIN
    ALTER TABLE [takeoff].[MaterialLines] ADD [Poles] int NOT NULL DEFAULT 0;
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229234926_WholeHouseCount'
)
BEGIN
    ALTER TABLE [takeoff].[Jobs] ADD [AcUnits] nvarchar(150) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229234926_WholeHouseCount'
)
BEGIN
    ALTER TABLE [takeoff].[Jobs] ADD [CarCharger] nvarchar(150) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229234926_WholeHouseCount'
)
BEGIN
    ALTER TABLE [takeoff].[Jobs] ADD [ElectricOrGas] nvarchar(150) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229234926_WholeHouseCount'
)
BEGIN
    ALTER TABLE [takeoff].[Jobs] ADD [ListFacts] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229234926_WholeHouseCount'
)
BEGIN
    ALTER TABLE [takeoff].[Jobs] ADD [MeterLocation] nvarchar(150) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229234926_WholeHouseCount'
)
BEGIN
    ALTER TABLE [takeoff].[Jobs] ADD [PanelLocations] nvarchar(150) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229234926_WholeHouseCount'
)
BEGIN
    ALTER TABLE [takeoff].[Jobs] ADD [Panels] nvarchar(150) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229234926_WholeHouseCount'
)
BEGIN
    ALTER TABLE [takeoff].[Jobs] ADD [ServiceSize] nvarchar(150) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229234926_WholeHouseCount'
)
BEGIN
    ALTER TABLE [takeoff].[Jobs] ADD [ServiceType] nvarchar(150) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229234926_WholeHouseCount'
)
BEGIN
    ALTER TABLE [takeoff].[Jobs] ADD [Sheets] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229234926_WholeHouseCount'
)
BEGIN
    ALTER TABLE [takeoff].[Jobs] ADD [UtilityDistance] nvarchar(150) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229234926_WholeHouseCount'
)
BEGIN
    ALTER TABLE [takeoff].[CountRuns] ADD [Symbols] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229234926_WholeHouseCount'
)
BEGIN
    EXEC(N'UPDATE [takeoff].[Devices] SET [Hint] = N'''', [Sort] = 38
    WHERE [Code] = N''data_jack'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229234926_WholeHouseCount'
)
BEGIN
    EXEC(N'UPDATE [takeoff].[Devices] SET [Hint] = N'''', [Sort] = 10
    WHERE [Code] = N''dimmer'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229234926_WholeHouseCount'
)
BEGIN
    EXEC(N'UPDATE [takeoff].[Devices] SET [Hint] = N'''', [Sort] = 41
    WHERE [Code] = N''disconnect'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229234926_WholeHouseCount'
)
BEGIN
    EXEC(N'UPDATE [takeoff].[Devices] SET [Hint] = N'''', [Sort] = 23
    WHERE [Code] = N''doorbell'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229234926_WholeHouseCount'
)
BEGIN
    EXEC(N'UPDATE [takeoff].[Devices] SET [Hint] = N'''', [Sort] = 40
    WHERE [Code] = N''equipment'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229234926_WholeHouseCount'
)
BEGIN
    EXEC(N'UPDATE [takeoff].[Devices] SET [Hint] = N'''', [Sort] = 18
    WHERE [Code] = N''fan_ceiling'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229234926_WholeHouseCount'
)
BEGIN
    EXEC(N'UPDATE [takeoff].[Devices] SET [Hint] = N'''', [Sort] = 19
    WHERE [Code] = N''fan_exhaust'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229234926_WholeHouseCount'
)
BEGIN
    EXEC(N'UPDATE [takeoff].[Devices] SET [Hint] = N'''', [Name] = N''Ceiling light fixture'', [Sort] = 14
    WHERE [Code] = N''light_ceiling'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229234926_WholeHouseCount'
)
BEGIN
    EXEC(N'UPDATE [takeoff].[Devices] SET [Hint] = N'''', [Name] = N''Exterior wall light'', [Sort] = 16
    WHERE [Code] = N''light_exterior'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229234926_WholeHouseCount'
)
BEGIN
    EXEC(N'UPDATE [takeoff].[Devices] SET [Hint] = N'''', [Sort] = 37
    WHERE [Code] = N''light_linear'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229234926_WholeHouseCount'
)
BEGIN
    EXEC(N'UPDATE [takeoff].[Devices] SET [Hint] = N'''', [Sort] = 34
    WHERE [Code] = N''light_pendant'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229234926_WholeHouseCount'
)
BEGIN
    EXEC(N'UPDATE [takeoff].[Devices] SET [Hint] = N'''', [Sort] = 35
    WHERE [Code] = N''light_recessed'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229234926_WholeHouseCount'
)
BEGIN
    EXEC(N'UPDATE [takeoff].[Devices] SET [Hint] = N'''', [Sort] = 36
    WHERE [Code] = N''light_stair'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229234926_WholeHouseCount'
)
BEGIN
    EXEC(N'UPDATE [takeoff].[Devices] SET [Hint] = N'''', [Name] = N''Vanity or indoor wall light'', [Sort] = 15
    WHERE [Code] = N''light_wall'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229234926_WholeHouseCount'
)
BEGIN
    EXEC(N'UPDATE [takeoff].[Devices] SET [Hint] = N'''', [Sort] = 43
    WHERE [Code] = N''other'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229234926_WholeHouseCount'
)
BEGIN
    EXEC(N'UPDATE [takeoff].[Devices] SET [Hint] = N'''', [Sort] = 42
    WHERE [Code] = N''panel'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229234926_WholeHouseCount'
)
BEGIN
    EXEC(N'UPDATE [takeoff].[Devices] SET [Hint] = N''''
    WHERE [Code] = N''receptacle'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229234926_WholeHouseCount'
)
BEGIN
    EXEC(N'UPDATE [takeoff].[Devices] SET [Hint] = N'''', [Name] = N''240V receptacle''
    WHERE [Code] = N''receptacle_240'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229234926_WholeHouseCount'
)
BEGIN
    EXEC(N'UPDATE [takeoff].[Devices] SET [Hint] = N'''', [Name] = N''GFCI receptacle, indoor or garage''
    WHERE [Code] = N''receptacle_gfci'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229234926_WholeHouseCount'
)
BEGIN
    EXEC(N'UPDATE [takeoff].[Devices] SET [Hint] = N'''', [Sort] = 32
    WHERE [Code] = N''receptacle_special'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229234926_WholeHouseCount'
)
BEGIN
    EXEC(N'UPDATE [takeoff].[Devices] SET [Hint] = N'''', [Name] = N''Weatherproof GFCI receptacle''
    WHERE [Code] = N''receptacle_wp'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229234926_WholeHouseCount'
)
BEGIN
    EXEC(N'UPDATE [takeoff].[Devices] SET [Hint] = N'''', [Sort] = 33
    WHERE [Code] = N''sensor'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229234926_WholeHouseCount'
)
BEGIN
    EXEC(N'UPDATE [takeoff].[Devices] SET [Hint] = N'''', [Name] = N''Smoke/CO alarm'', [Sort] = 21
    WHERE [Code] = N''smoke_co'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229234926_WholeHouseCount'
)
BEGIN
    EXEC(N'UPDATE [takeoff].[Devices] SET [Hint] = N'''', [Sort] = 7
    WHERE [Code] = N''switch_1p'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229234926_WholeHouseCount'
)
BEGIN
    EXEC(N'UPDATE [takeoff].[Devices] SET [Hint] = N'''', [Sort] = 8
    WHERE [Code] = N''switch_3w'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229234926_WholeHouseCount'
)
BEGIN
    EXEC(N'UPDATE [takeoff].[Devices] SET [Hint] = N'''', [Sort] = 9
    WHERE [Code] = N''switch_4w'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229234926_WholeHouseCount'
)
BEGIN
    EXEC(N'UPDATE [takeoff].[Devices] SET [Hint] = N'''', [Sort] = 24
    WHERE [Code] = N''thermostat'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229234926_WholeHouseCount'
)
BEGIN
    EXEC(N'UPDATE [takeoff].[Devices] SET [Hint] = N'''', [Sort] = 39
    WHERE [Code] = N''tv_jack'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229234926_WholeHouseCount'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Code', N'Hint', N'Name', N'Sort') AND [object_id] = OBJECT_ID(N'[takeoff].[Devices]'))
        SET IDENTITY_INSERT [takeoff].[Devices] ON;
    EXEC(N'INSERT INTO [takeoff].[Devices] ([Code], [Hint], [Name], [Sort])
    VALUES (N''box_1'', N'''', N''Switch box, 1-gang'', 25),
    (N''box_2'', N'''', N''Switch box, 2-gang'', 26),
    (N''box_3'', N'''', N''Switch box, 3-gang'', 27),
    (N''box_4'', N'''', N''Switch box, 4-gang'', 28),
    (N''box_5'', N'''', N''Switch box, 5-gang or larger'', 29),
    (N''fan_wired'', N'''', N''Wired fan location with no light drawn'', 31),
    (N''fan_wired_light'', N'''', N''Wired fan location with a light drawn'', 30),
    (N''light_flood'', N'''', N''Flood light'', 17),
    (N''light_led_dry'', N'''', N''Recessed or surface LED light, dry location'', 11),
    (N''light_led_outdoor'', N'''', N''Recessed or surface LED light, outdoor'', 13),
    (N''light_led_wet'', N'''', N''Recessed or surface LED light, tub or shower'', 12),
    (N''receptacle_ceiling'', N'''', N''Ceiling receptacle'', 6),
    (N''receptacle_floor'', N'''', N''Floor receptacle'', 4),
    (N''receptacle_popup'', N'''', N''Counter pop-up receptacle'', 5),
    (N''smoke'', N'''', N''Smoke alarm'', 20),
    (N''tv_data'', N'''', N''TV or data outlet'', 22)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Code', N'Hint', N'Name', N'Sort') AND [object_id] = OBJECT_ID(N'[takeoff].[Devices]'))
        SET IDENTITY_INSERT [takeoff].[Devices] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [takeoff].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229234926_WholeHouseCount'
)
BEGIN
    INSERT INTO [takeoff].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261229234926_WholeHouseCount', N'10.0.16');
END;

COMMIT;
GO

