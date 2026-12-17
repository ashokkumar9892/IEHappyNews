# Local development setup

## Prerequisites

| Tool | Version used |
|---|---|
| .NET SDK | 10.0 |
| Node.js / npm | 24 / 11 |
| SQL Server | 2019+ (Developer or Express), Windows authentication or a SQL login |
| (optional) `dotnet-ef` | 10.x — only to create new migrations |

## 1. Backend API

```bash
cd backend/src/IEHappyNews.Api
dotnet run --launch-profile http        # http://localhost:5080
```

`appsettings.Development.json` points at `Server=localhost;Database=IEHappyNews_Dev;Trusted_Connection=True`.
On first start the API:

1. applies EF Core migrations (creates `IEHappyNews_Dev` if needed),
2. creates the IE Happy News site with categories, counties, cities, house ads and its domains
   (`iehappynews.com`, `www.iehappynews.com`, `localhost`, `127.0.0.1`),
3. seeds the fictional demonstration stories and vintage ads (Development only),
4. prints a **first-time setup token** in the console because no administrator exists yet:

   ```
   FIRST-TIME SETUP: sites without an administrator: iehappynews. Open /wire-room/setup and use setup token XXXXXXXX...
   ```

To use a different SQL Server, override the connection string without editing tracked files:

```bash
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=.\SQLEXPRESS;Database=IEHappyNews_Dev;Trusted_Connection=True;TrustServerCertificate=True"
# or: set ConnectionStrings__DefaultConnection=...
```

Swagger UI is available in Development at http://localhost:5080/swagger.

## 2. Frontend

```bash
cd frontend
npm install
npm start                 # ng serve on http://localhost:4200 with /api proxied to :5080 (proxy.conf.json)
```

Production-like (server-side rendering):

```bash
npm run build
set API_INTERNAL_URL=http://localhost:5080
npm run serve:ssr:frontend   # http://localhost:4000
```

## 3. Create the first administrator

Open http://localhost:4000/wire-room/setup (or :4200), paste the setup token from the API console, and choose your
email and password (at least 10 characters with upper- and lower-case letters and a number). The setup page only works
while the site has no administrator.

## 4. Tests

```bash
# Backend: unit + integration tests. Creates and drops a separate database, IEHappyNews_Tests.
# Stop a running API first (it locks the build output on Windows).
cd backend && dotnet test

# Frontend end-to-end + screenshots (needs API and SSR server running) — see frontend/e2e/README.md
cd frontend && npm run e2e
```

## Troubleshooting

* **Every page is blank / client-only** — the SSR server only renders hostnames in `ALLOWED_HOSTS` (default `localhost,127.0.0.1`).
* **"This website is not configured" (404 from the API)** — the hostname is not in the `SiteDomains` table; add it with
  `Seed:ExtraDomains` in development or see NEW_CUSTOMER_SETUP.md.
* **Build error "file is locked by IEHappyNews.Api"** — stop the running API before `dotnet test` / `dotnet build`.
