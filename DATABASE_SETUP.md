# Database setup (Microsoft SQL Server)

One database holds every newspaper; rows are separated by `SiteId`.

## Schema overview

| Group | Tables |
|---|---|
| Sites | `Sites`, `SiteDomains` (hostname → site), `SiteSettings` |
| Accounts | ASP.NET Identity tables (`AspNetUsers`, …), `UserSites` (user ↔ site ↔ role) |
| Content | `Categories`, `Counties`, `Cities`, `NewsStories`, `PublishedUrlHistory`, `StorySubmissions`, `Advertisements`, `MediaFiles` |
| Homepage | `HomepageLayouts` (one Draft + one Published per site), `HomepageLayoutSections`, `HomepageLayoutItems` |
| Analytics | `PageViews`, `StoryClicks`, `AdvertisementClicks`, `AdvertisementImpressions` (hashed visitor id, no IP) |
| Audit | `AuditLogs` |

Key constraints:

* `NewsStories (SiteId, NormalizedUrl)` — **unique** where `IsDeleted = 0` (duplicate articles are impossible even under concurrency).
* `PublishedUrlHistory (SiteId, NormalizedUrl)` — unique; remembers every URL ever published so re-publishing after a delete needs confirmation.
* `SiteDomains (Hostname)` — unique.
* `HomepageLayoutItems` — check constraint: exactly one of `StoryId` / `AdvertisementId` is set, matching `ItemType`.

## Option A — let the API migrate (development / small installs)

`Database:ApplyMigrationsOnStartup=true` (default) makes the API create and upgrade the database on start-up.
The SQL login then needs `db_owner` on the database (or `dbcreator` to create it).

## Option B — DBA-run script (recommended for production)

1. Create an empty database, e.g. `IEHappyNews`.
2. Run [`database/IEHappyNews_schema.sql`](database/IEHappyNews_schema.sql). It is **idempotent**: it checks
   `__EFMigrationsHistory` and applies only migrations not yet applied, so it is safe to re-run after upgrades.
3. Create a least-privilege application login:

   ```sql
   CREATE LOGIN iehn_app WITH PASSWORD = '<strong password from your secret store>';
   USE IEHappyNews;
   CREATE USER iehn_app FOR LOGIN iehn_app;
   ALTER ROLE db_datareader ADD MEMBER iehn_app;
   ALTER ROLE db_datawriter ADD MEMBER iehn_app;
   ```

4. Set `Database:ApplyMigrationsOnStartup=false` for the API.

On first start against an empty schema the API creates the IE Happy News site record and its reference data
(categories, counties, cities, house ads). It never deletes or overwrites existing data.

## Regenerating the script after a model change

```bash
cd backend
dotnet ef migrations add <Name> -p src/IEHappyNews.Infrastructure -s src/IEHappyNews.Api -o Data/Migrations
dotnet ef migrations script --idempotent -p src/IEHappyNews.Infrastructure -s src/IEHappyNews.Api -o ../database/IEHappyNews_schema.sql
```

(Design-time tools use `IEHN_DESIGN_CONNECTION` or a local `IEHappyNews_Design` database — never production.)

## Backups and retention

* Back up the database with your normal SQL Server schedule (full nightly + log backups).
* Also back up the uploads folder (`Storage:UploadsPath`) and the data-protection keys folder (`DataProtection:KeysPath`).
* Analytics tables grow with traffic; to keep a year of history:

  ```sql
  DELETE FROM PageViews WHERE OccurredAt < DATEADD(year, -1, SYSUTCDATETIME());
  -- likewise StoryClicks, AdvertisementClicks, AdvertisementImpressions
  ```

## Test databases

Integration tests create and drop **`IEHappyNews_Tests`** (override with `IEHN_TEST_CONNECTION`). The test fixture refuses
to run unless the database name ends in `_Tests` and verifies the live connection before writing anything.
