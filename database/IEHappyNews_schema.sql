IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE TABLE [AspNetRoles] (
        [Id] nvarchar(450) NOT NULL,
        [Name] nvarchar(256) NULL,
        [NormalizedName] nvarchar(256) NULL,
        [ConcurrencyStamp] nvarchar(max) NULL,
        CONSTRAINT [PK_AspNetRoles] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE TABLE [AspNetUsers] (
        [Id] nvarchar(450) NOT NULL,
        [DisplayName] nvarchar(100) NOT NULL,
        [IsActive] bit NOT NULL,
        [CreatedDate] datetime2 NOT NULL,
        [LastLoginDate] datetime2 NULL,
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
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE TABLE [AuditLogs] (
        [AuditLogId] bigint NOT NULL IDENTITY,
        [SiteId] int NOT NULL,
        [UserId] nvarchar(450) NULL,
        [UserName] nvarchar(256) NULL,
        [Action] nvarchar(60) NOT NULL,
        [EntityType] nvarchar(60) NOT NULL,
        [EntityId] nvarchar(60) NULL,
        [Details] nvarchar(2000) NULL,
        [CreatedDate] datetime2 NOT NULL,
        CONSTRAINT [PK_AuditLogs] PRIMARY KEY ([AuditLogId])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE TABLE [Sites] (
        [SiteId] int NOT NULL IDENTITY,
        [Name] nvarchar(150) NOT NULL,
        [SiteKey] nvarchar(60) NOT NULL,
        [IsActive] bit NOT NULL,
        [CreatedDate] datetime2 NOT NULL,
        [ModifiedDate] datetime2 NOT NULL,
        CONSTRAINT [PK_Sites] PRIMARY KEY ([SiteId])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE TABLE [AspNetRoleClaims] (
        [Id] int NOT NULL IDENTITY,
        [RoleId] nvarchar(450) NOT NULL,
        [ClaimType] nvarchar(max) NULL,
        [ClaimValue] nvarchar(max) NULL,
        CONSTRAINT [PK_AspNetRoleClaims] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AspNetRoleClaims_AspNetRoles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [AspNetRoles] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE TABLE [AspNetUserClaims] (
        [Id] int NOT NULL IDENTITY,
        [UserId] nvarchar(450) NOT NULL,
        [ClaimType] nvarchar(max) NULL,
        [ClaimValue] nvarchar(max) NULL,
        CONSTRAINT [PK_AspNetUserClaims] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AspNetUserClaims_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE TABLE [AspNetUserLogins] (
        [LoginProvider] nvarchar(450) NOT NULL,
        [ProviderKey] nvarchar(450) NOT NULL,
        [ProviderDisplayName] nvarchar(max) NULL,
        [UserId] nvarchar(450) NOT NULL,
        CONSTRAINT [PK_AspNetUserLogins] PRIMARY KEY ([LoginProvider], [ProviderKey]),
        CONSTRAINT [FK_AspNetUserLogins_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE TABLE [AspNetUserRoles] (
        [UserId] nvarchar(450) NOT NULL,
        [RoleId] nvarchar(450) NOT NULL,
        CONSTRAINT [PK_AspNetUserRoles] PRIMARY KEY ([UserId], [RoleId]),
        CONSTRAINT [FK_AspNetUserRoles_AspNetRoles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [AspNetRoles] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_AspNetUserRoles_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE TABLE [AspNetUserTokens] (
        [UserId] nvarchar(450) NOT NULL,
        [LoginProvider] nvarchar(450) NOT NULL,
        [Name] nvarchar(450) NOT NULL,
        [Value] nvarchar(max) NULL,
        CONSTRAINT [PK_AspNetUserTokens] PRIMARY KEY ([UserId], [LoginProvider], [Name]),
        CONSTRAINT [FK_AspNetUserTokens_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE TABLE [Advertisements] (
        [AdvertisementId] int NOT NULL IDENTITY,
        [SiteId] int NOT NULL,
        [AdvertisementName] nvarchar(150) NOT NULL,
        [AdvertiserName] nvarchar(150) NOT NULL,
        [Template] int NOT NULL,
        [ImagePath] nvarchar(500) NULL,
        [AlternativeText] nvarchar(300) NULL,
        [Headline] nvarchar(150) NULL,
        [Subheadline] nvarchar(200) NULL,
        [BodyText] nvarchar(600) NULL,
        [CallToAction] nvarchar(100) NULL,
        [DisplayUrl] nvarchar(100) NULL,
        [DestinationUrl] nvarchar(2000) NOT NULL,
        [StartDate] datetime2 NULL,
        [EndDate] datetime2 NULL,
        [DisplayOrder] int NOT NULL,
        [ColumnSpan] int NOT NULL,
        [IsActive] bit NOT NULL,
        [IsDeleted] bit NOT NULL,
        [DeletedDate] datetime2 NULL,
        [CreatedDate] datetime2 NOT NULL,
        [ModifiedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(256) NULL,
        [ModifiedBy] nvarchar(256) NULL,
        CONSTRAINT [PK_Advertisements] PRIMARY KEY ([AdvertisementId]),
        CONSTRAINT [FK_Advertisements_Sites_SiteId] FOREIGN KEY ([SiteId]) REFERENCES [Sites] ([SiteId]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE TABLE [Categories] (
        [CategoryId] int NOT NULL IDENTITY,
        [SiteId] int NOT NULL,
        [Name] nvarchar(80) NOT NULL,
        [Slug] nvarchar(80) NOT NULL,
        [DisplayOrder] int NOT NULL,
        [ShowInNavigation] bit NOT NULL,
        [IsActive] bit NOT NULL,
        CONSTRAINT [PK_Categories] PRIMARY KEY ([CategoryId]),
        CONSTRAINT [FK_Categories_Sites_SiteId] FOREIGN KEY ([SiteId]) REFERENCES [Sites] ([SiteId]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE TABLE [Counties] (
        [CountyId] int NOT NULL IDENTITY,
        [SiteId] int NOT NULL,
        [Name] nvarchar(100) NOT NULL,
        [Slug] nvarchar(100) NOT NULL,
        [DisplayOrder] int NOT NULL,
        [IsActive] bit NOT NULL,
        CONSTRAINT [PK_Counties] PRIMARY KEY ([CountyId]),
        CONSTRAINT [FK_Counties_Sites_SiteId] FOREIGN KEY ([SiteId]) REFERENCES [Sites] ([SiteId]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE TABLE [HomepageLayouts] (
        [HomepageLayoutId] int NOT NULL IDENTITY,
        [SiteId] int NOT NULL,
        [Status] int NOT NULL,
        [ModifiedDate] datetime2 NOT NULL,
        [ModifiedBy] nvarchar(256) NULL,
        [PublishedDate] datetime2 NULL,
        [PublishedBy] nvarchar(256) NULL,
        CONSTRAINT [PK_HomepageLayouts] PRIMARY KEY ([HomepageLayoutId]),
        CONSTRAINT [FK_HomepageLayouts_Sites_SiteId] FOREIGN KEY ([SiteId]) REFERENCES [Sites] ([SiteId]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE TABLE [MediaFiles] (
        [MediaFileId] int NOT NULL IDENTITY,
        [SiteId] int NOT NULL,
        [StoredFileName] nvarchar(100) NOT NULL,
        [OriginalFileName] nvarchar(260) NOT NULL,
        [ContentType] nvarchar(50) NOT NULL,
        [SizeBytes] bigint NOT NULL,
        [Width] int NOT NULL,
        [Height] int NOT NULL,
        [Purpose] nvarchar(40) NULL,
        [CreatedBy] nvarchar(256) NULL,
        [CreatedDate] datetime2 NOT NULL,
        [IsDeleted] bit NOT NULL,
        [DeletedDate] datetime2 NULL,
        CONSTRAINT [PK_MediaFiles] PRIMARY KEY ([MediaFileId]),
        CONSTRAINT [FK_MediaFiles_Sites_SiteId] FOREIGN KEY ([SiteId]) REFERENCES [Sites] ([SiteId]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE TABLE [PageViews] (
        [Id] bigint NOT NULL IDENTITY,
        [Path] nvarchar(400) NOT NULL,
        [ReferrerHost] nvarchar(253) NULL,
        [DeviceType] nvarchar(20) NULL,
        [SiteId] int NOT NULL,
        [VisitorHash] nvarchar(64) NOT NULL,
        [OccurredAt] datetime2 NOT NULL,
        [LocalDate] date NOT NULL,
        [IsBot] bit NOT NULL,
        [IsValid] bit NOT NULL,
        CONSTRAINT [PK_PageViews] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_PageViews_Sites_SiteId] FOREIGN KEY ([SiteId]) REFERENCES [Sites] ([SiteId]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE TABLE [PublishedUrlHistory] (
        [PublishedUrlHistoryId] int NOT NULL IDENTITY,
        [SiteId] int NOT NULL,
        [NormalizedUrl] nvarchar(800) NOT NULL,
        [OriginalUrl] nvarchar(2000) NOT NULL,
        [StoryId] int NULL,
        [Headline] nvarchar(300) NULL,
        [FirstPublishedDate] datetime2 NOT NULL,
        CONSTRAINT [PK_PublishedUrlHistory] PRIMARY KEY ([PublishedUrlHistoryId]),
        CONSTRAINT [FK_PublishedUrlHistory_Sites_SiteId] FOREIGN KEY ([SiteId]) REFERENCES [Sites] ([SiteId]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE TABLE [SiteDomains] (
        [SiteDomainId] int NOT NULL IDENTITY,
        [SiteId] int NOT NULL,
        [Hostname] nvarchar(253) NOT NULL,
        [IsPrimary] bit NOT NULL,
        [CreatedDate] datetime2 NOT NULL,
        CONSTRAINT [PK_SiteDomains] PRIMARY KEY ([SiteDomainId]),
        CONSTRAINT [FK_SiteDomains_Sites_SiteId] FOREIGN KEY ([SiteId]) REFERENCES [Sites] ([SiteId]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE TABLE [SiteSettings] (
        [SiteId] int NOT NULL,
        [WebsiteName] nvarchar(150) NOT NULL,
        [DomainName] nvarchar(253) NOT NULL,
        [MastheadText] nvarchar(150) NOT NULL,
        [LogoPath] nvarchar(500) NULL,
        [Tagline] nvarchar(200) NOT NULL,
        [Subtitle] nvarchar(200) NOT NULL,
        [GeographicArea] nvarchar(200) NOT NULL,
        [State] nvarchar(60) NOT NULL,
        [TimeZone] nvarchar(80) NOT NULL,
        [TopBarRightText] nvarchar(80) NOT NULL,
        [LaunchDate] datetime2 NOT NULL,
        [PrimaryColor] nvarchar(7) NOT NULL,
        [SecondaryColor] nvarchar(7) NOT NULL,
        [BackgroundColor] nvarchar(7) NOT NULL,
        [MastheadFont] nvarchar(80) NOT NULL,
        [BodyFont] nvarchar(80) NOT NULL,
        [ContactEmail] nvarchar(254) NOT NULL,
        [AboutUsContent] nvarchar(max) NOT NULL,
        [PrivacyPolicy] nvarchar(max) NOT NULL,
        [TermsAndConditions] nvarchar(max) NOT NULL,
        [AdvertiseContent] nvarchar(max) NOT NULL,
        [FooterContent] nvarchar(2000) NOT NULL,
        [SocialMediaLinksJson] nvarchar(max) NOT NULL,
        [PromoLinksJson] nvarchar(max) NOT NULL,
        [AdFrequency] int NOT NULL,
        [AutoArchiveEnabled] bit NOT NULL,
        [AutoArchiveDays] int NOT NULL,
        [SeoTitle] nvarchar(200) NOT NULL,
        [SeoDescription] nvarchar(400) NOT NULL,
        [SeoKeywords] nvarchar(400) NOT NULL,
        [OgImagePath] nvarchar(500) NULL,
        [IsActive] bit NOT NULL,
        [ModifiedDate] datetime2 NOT NULL,
        [ModifiedBy] nvarchar(256) NULL,
        CONSTRAINT [PK_SiteSettings] PRIMARY KEY ([SiteId]),
        CONSTRAINT [FK_SiteSettings_Sites_SiteId] FOREIGN KEY ([SiteId]) REFERENCES [Sites] ([SiteId]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE TABLE [StorySubmissions] (
        [SubmissionId] int NOT NULL IDENTITY,
        [SiteId] int NOT NULL,
        [OriginalUrl] nvarchar(2000) NOT NULL,
        [NormalizedUrl] nvarchar(800) NOT NULL,
        [SuggestedHeadline] nvarchar(300) NULL,
        [ContributorName] nvarchar(100) NULL,
        [AllowNameDisplay] bit NOT NULL,
        [Comments] nvarchar(2000) NULL,
        [Status] int NOT NULL,
        [AdminNotes] nvarchar(2000) NULL,
        [EditedHeadline] nvarchar(300) NULL,
        [NewsSource] nvarchar(150) NULL,
        [CategoryId] int NULL,
        [CountyId] int NULL,
        [CityId] int NULL,
        [ReviewedBy] nvarchar(256) NULL,
        [ReviewedDate] datetime2 NULL,
        [StoryId] int NULL,
        [SubmitterHash] nvarchar(64) NULL,
        [CreatedDate] datetime2 NOT NULL,
        [ModifiedDate] datetime2 NOT NULL,
        CONSTRAINT [PK_StorySubmissions] PRIMARY KEY ([SubmissionId]),
        CONSTRAINT [FK_StorySubmissions_Sites_SiteId] FOREIGN KEY ([SiteId]) REFERENCES [Sites] ([SiteId]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE TABLE [UserSites] (
        [UserId] nvarchar(450) NOT NULL,
        [SiteId] int NOT NULL,
        [Role] nvarchar(20) NOT NULL,
        [CreatedDate] datetime2 NOT NULL,
        CONSTRAINT [PK_UserSites] PRIMARY KEY ([UserId], [SiteId]),
        CONSTRAINT [FK_UserSites_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_UserSites_Sites_SiteId] FOREIGN KEY ([SiteId]) REFERENCES [Sites] ([SiteId]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE TABLE [AdvertisementClicks] (
        [Id] bigint NOT NULL IDENTITY,
        [AdvertisementId] int NOT NULL,
        [ReferrerPath] nvarchar(400) NULL,
        [SiteId] int NOT NULL,
        [VisitorHash] nvarchar(64) NOT NULL,
        [OccurredAt] datetime2 NOT NULL,
        [LocalDate] date NOT NULL,
        [IsBot] bit NOT NULL,
        [IsValid] bit NOT NULL,
        CONSTRAINT [PK_AdvertisementClicks] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AdvertisementClicks_Advertisements_AdvertisementId] FOREIGN KEY ([AdvertisementId]) REFERENCES [Advertisements] ([AdvertisementId]),
        CONSTRAINT [FK_AdvertisementClicks_Sites_SiteId] FOREIGN KEY ([SiteId]) REFERENCES [Sites] ([SiteId]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE TABLE [AdvertisementImpressions] (
        [Id] bigint NOT NULL IDENTITY,
        [AdvertisementId] int NOT NULL,
        [Path] nvarchar(400) NULL,
        [SiteId] int NOT NULL,
        [VisitorHash] nvarchar(64) NOT NULL,
        [OccurredAt] datetime2 NOT NULL,
        [LocalDate] date NOT NULL,
        [IsBot] bit NOT NULL,
        [IsValid] bit NOT NULL,
        CONSTRAINT [PK_AdvertisementImpressions] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AdvertisementImpressions_Advertisements_AdvertisementId] FOREIGN KEY ([AdvertisementId]) REFERENCES [Advertisements] ([AdvertisementId]),
        CONSTRAINT [FK_AdvertisementImpressions_Sites_SiteId] FOREIGN KEY ([SiteId]) REFERENCES [Sites] ([SiteId]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE TABLE [Cities] (
        [CityId] int NOT NULL IDENTITY,
        [SiteId] int NOT NULL,
        [CountyId] int NOT NULL,
        [Name] nvarchar(100) NOT NULL,
        [IsActive] bit NOT NULL,
        CONSTRAINT [PK_Cities] PRIMARY KEY ([CityId]),
        CONSTRAINT [FK_Cities_Counties_CountyId] FOREIGN KEY ([CountyId]) REFERENCES [Counties] ([CountyId]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE TABLE [HomepageLayoutSections] (
        [HomepageLayoutSectionId] int NOT NULL IDENTITY,
        [HomepageLayoutId] int NOT NULL,
        [Position] int NOT NULL,
        [SectionType] int NOT NULL,
        CONSTRAINT [PK_HomepageLayoutSections] PRIMARY KEY ([HomepageLayoutSectionId]),
        CONSTRAINT [FK_HomepageLayoutSections_HomepageLayouts_HomepageLayoutId] FOREIGN KEY ([HomepageLayoutId]) REFERENCES [HomepageLayouts] ([HomepageLayoutId]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE TABLE [NewsStories] (
        [StoryId] int NOT NULL IDENTITY,
        [SiteId] int NOT NULL,
        [Headline] nvarchar(300) NOT NULL,
        [OriginalArticleUrl] nvarchar(2000) NOT NULL,
        [NormalizedUrl] nvarchar(800) NOT NULL,
        [NewsSource] nvarchar(150) NOT NULL,
        [ShortDescription] nvarchar(1000) NULL,
        [ImageUrl] nvarchar(1000) NULL,
        [ImageAltText] nvarchar(300) NULL,
        [CategoryId] int NULL,
        [CountyId] int NULL,
        [CityId] int NULL,
        [HeadlineType] int NOT NULL,
        [ColumnSpan] int NOT NULL,
        [FontSize] int NOT NULL,
        [DisplayOrder] int NOT NULL,
        [IsFeatured] bit NOT NULL,
        [IsPublished] bit NOT NULL,
        [IsArchived] bit NOT NULL,
        [ArchivedDate] datetime2 NULL,
        [PublishedDate] datetime2 NULL,
        [ArticleDate] datetime2 NULL,
        [SubmittedBy] nvarchar(100) NULL,
        [ShowContributorName] bit NOT NULL,
        [SubmissionId] int NULL,
        [IsDemo] bit NOT NULL,
        [IsDeleted] bit NOT NULL,
        [DeletedDate] datetime2 NULL,
        [CreatedDate] datetime2 NOT NULL,
        [ModifiedDate] datetime2 NOT NULL,
        [CreatedBy] nvarchar(256) NULL,
        [ModifiedBy] nvarchar(256) NULL,
        CONSTRAINT [PK_NewsStories] PRIMARY KEY ([StoryId]),
        CONSTRAINT [FK_NewsStories_Categories_CategoryId] FOREIGN KEY ([CategoryId]) REFERENCES [Categories] ([CategoryId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_NewsStories_Cities_CityId] FOREIGN KEY ([CityId]) REFERENCES [Cities] ([CityId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_NewsStories_Counties_CountyId] FOREIGN KEY ([CountyId]) REFERENCES [Counties] ([CountyId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_NewsStories_Sites_SiteId] FOREIGN KEY ([SiteId]) REFERENCES [Sites] ([SiteId]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE TABLE [HomepageLayoutItems] (
        [HomepageLayoutItemId] int NOT NULL IDENTITY,
        [HomepageLayoutSectionId] int NOT NULL,
        [SlotIndex] int NOT NULL,
        [Position] int NOT NULL,
        [ItemType] int NOT NULL,
        [StoryId] int NULL,
        [AdvertisementId] int NULL,
        [FontSize] int NULL,
        CONSTRAINT [PK_HomepageLayoutItems] PRIMARY KEY ([HomepageLayoutItemId]),
        CONSTRAINT [CK_LayoutItem_Target] CHECK (([ItemType] = 1 AND [StoryId] IS NOT NULL AND [AdvertisementId] IS NULL) OR ([ItemType] = 2 AND [AdvertisementId] IS NOT NULL AND [StoryId] IS NULL)),
        CONSTRAINT [FK_HomepageLayoutItems_Advertisements_AdvertisementId] FOREIGN KEY ([AdvertisementId]) REFERENCES [Advertisements] ([AdvertisementId]),
        CONSTRAINT [FK_HomepageLayoutItems_HomepageLayoutSections_HomepageLayoutSectionId] FOREIGN KEY ([HomepageLayoutSectionId]) REFERENCES [HomepageLayoutSections] ([HomepageLayoutSectionId]) ON DELETE CASCADE,
        CONSTRAINT [FK_HomepageLayoutItems_NewsStories_StoryId] FOREIGN KEY ([StoryId]) REFERENCES [NewsStories] ([StoryId])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE TABLE [StoryClicks] (
        [Id] bigint NOT NULL IDENTITY,
        [StoryId] int NOT NULL,
        [ReferrerPath] nvarchar(400) NULL,
        [SiteId] int NOT NULL,
        [VisitorHash] nvarchar(64) NOT NULL,
        [OccurredAt] datetime2 NOT NULL,
        [LocalDate] date NOT NULL,
        [IsBot] bit NOT NULL,
        [IsValid] bit NOT NULL,
        CONSTRAINT [PK_StoryClicks] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_StoryClicks_NewsStories_StoryId] FOREIGN KEY ([StoryId]) REFERENCES [NewsStories] ([StoryId]),
        CONSTRAINT [FK_StoryClicks_Sites_SiteId] FOREIGN KEY ([SiteId]) REFERENCES [Sites] ([SiteId]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AdvertisementClicks_AdvertisementId] ON [AdvertisementClicks] ([AdvertisementId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AdvertisementClicks_SiteId_AdvertisementId_VisitorHash_OccurredAt] ON [AdvertisementClicks] ([SiteId], [AdvertisementId], [VisitorHash], [OccurredAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AdvertisementClicks_SiteId_LocalDate] ON [AdvertisementClicks] ([SiteId], [LocalDate]) INCLUDE ([AdvertisementId], [IsValid]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AdvertisementImpressions_AdvertisementId] ON [AdvertisementImpressions] ([AdvertisementId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AdvertisementImpressions_SiteId_AdvertisementId_VisitorHash_OccurredAt] ON [AdvertisementImpressions] ([SiteId], [AdvertisementId], [VisitorHash], [OccurredAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AdvertisementImpressions_SiteId_LocalDate] ON [AdvertisementImpressions] ([SiteId], [LocalDate]) INCLUDE ([AdvertisementId], [IsValid]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Advertisements_SiteId_IsDeleted_IsActive] ON [Advertisements] ([SiteId], [IsDeleted], [IsActive]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AspNetRoleClaims_RoleId] ON [AspNetRoleClaims] ([RoleId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [RoleNameIndex] ON [AspNetRoles] ([NormalizedName]) WHERE [NormalizedName] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AspNetUserClaims_UserId] ON [AspNetUserClaims] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AspNetUserLogins_UserId] ON [AspNetUserLogins] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AspNetUserRoles_RoleId] ON [AspNetUserRoles] ([RoleId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE INDEX [EmailIndex] ON [AspNetUsers] ([NormalizedEmail]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UserNameIndex] ON [AspNetUsers] ([NormalizedUserName]) WHERE [NormalizedUserName] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AuditLogs_SiteId_CreatedDate] ON [AuditLogs] ([SiteId], [CreatedDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Categories_SiteId_Slug] ON [Categories] ([SiteId], [Slug]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Cities_CountyId] ON [Cities] ([CountyId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Cities_SiteId_CountyId_Name] ON [Cities] ([SiteId], [CountyId], [Name]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Counties_SiteId_Slug] ON [Counties] ([SiteId], [Slug]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_HomepageLayoutItems_AdvertisementId] ON [HomepageLayoutItems] ([AdvertisementId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_HomepageLayoutItems_HomepageLayoutSectionId_SlotIndex_Position] ON [HomepageLayoutItems] ([HomepageLayoutSectionId], [SlotIndex], [Position]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_HomepageLayoutItems_StoryId] ON [HomepageLayoutItems] ([StoryId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_HomepageLayouts_SiteId_Status] ON [HomepageLayouts] ([SiteId], [Status]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_HomepageLayoutSections_HomepageLayoutId_Position] ON [HomepageLayoutSections] ([HomepageLayoutId], [Position]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_MediaFiles_SiteId] ON [MediaFiles] ([SiteId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_MediaFiles_StoredFileName] ON [MediaFiles] ([StoredFileName]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_NewsStories_CategoryId] ON [NewsStories] ([CategoryId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_NewsStories_CityId] ON [NewsStories] ([CityId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_NewsStories_CountyId] ON [NewsStories] ([CountyId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_NewsStories_SiteId_CategoryId] ON [NewsStories] ([SiteId], [CategoryId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_NewsStories_SiteId_CountyId] ON [NewsStories] ([SiteId], [CountyId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_NewsStories_SiteId_IsDeleted_IsArchived_IsPublished_PublishedDate] ON [NewsStories] ([SiteId], [IsDeleted], [IsArchived], [IsPublished], [PublishedDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_NewsStories_Site_NormalizedUrl_Live] ON [NewsStories] ([SiteId], [NormalizedUrl]) WHERE [IsDeleted] = 0');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_PageViews_SiteId_LocalDate] ON [PageViews] ([SiteId], [LocalDate]) INCLUDE ([VisitorHash], [IsValid]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_PublishedUrlHistory_SiteId_NormalizedUrl] ON [PublishedUrlHistory] ([SiteId], [NormalizedUrl]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_SiteDomains_Hostname] ON [SiteDomains] ([Hostname]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_SiteDomains_SiteId] ON [SiteDomains] ([SiteId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Sites_SiteKey] ON [Sites] ([SiteKey]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_StoryClicks_SiteId_LocalDate] ON [StoryClicks] ([SiteId], [LocalDate]) INCLUDE ([StoryId], [IsValid]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_StoryClicks_SiteId_StoryId_VisitorHash_OccurredAt] ON [StoryClicks] ([SiteId], [StoryId], [VisitorHash], [OccurredAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_StoryClicks_StoryId] ON [StoryClicks] ([StoryId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_StorySubmissions_SiteId_NormalizedUrl] ON [StorySubmissions] ([SiteId], [NormalizedUrl]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_StorySubmissions_SiteId_Status_CreatedDate] ON [StorySubmissions] ([SiteId], [Status], [CreatedDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_StorySubmissions_SiteId_SubmitterHash_CreatedDate] ON [StorySubmissions] ([SiteId], [SubmitterHash], [CreatedDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_UserSites_SiteId] ON [UserSites] ([SiteId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217002645_InitialCreate'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261217002645_InitialCreate', N'10.0.16');
END;

COMMIT;
GO

