# IE Happy News

A 1960s-newspaper-style aggregator of positive local news for Riverside and San Bernardino counties, built as a reusable,
multi-site framework: one installation can run many independent local "happy news" papers, each on its own domain.

> **No Bad News. No Politics. No Paywalls.** — headlines link out to the original publishers; nothing is copied or scraped.

![Homepage](screenshots/homepage-1366.jpg)

## What is included

| Area | Highlights |
|---|---|
| **Public newspaper** | Blackletter masthead, dateline top bar (Pacific time), lead story, two- and three-column sections, vintage ads, county and category sections, Back Issues archive, "Submit a Happy News Story", About/Privacy/Terms/Advertise pages, server-side rendering, sitemap, robots.txt, structured data |
| **The Wire Room** (`/wire-room`) | Dashboard, stories (draft / schedule / publish / feature / archive / restore / soft delete), duplicate-URL protection, drag-and-drop homepage designer with draft & publish, vintage ad builder with scheduling and statistics, reader-submission review queue, analytics with CSV export, settings, users |
| **Analytics** | Every story and ad click goes through `/api/redirect/...` (destination always read from the database — never from the request). Bots, rapid repeats and editors' own clicks are excluded from "valid" counts. No IP addresses are stored; visitors are estimated with a daily-rotating keyed hash. |
| **Multi-tenant** | Each request's hostname selects the newspaper; every table carries `SiteId` and EF Core query filters enforce isolation. Accounts are granted per site. |
| **Security** | Cookie auth with lockout, CSRF tokens, per-endpoint rate limits, first-time setup token (no default passwords), image uploads verified by content and served from outside the web root with a sandbox CSP, strict security headers. |

## Architecture

```
Browser ──► Node SSR server (Angular 21, port 4000) ──► ASP.NET Core 10 API (port 5080) ──► SQL Server
             serves pages + proxies /api, /media,         Core / Infrastructure / Api
             /sitemap.xml, /robots.txt                     EF Core 10, Identity, Serilog
```

```
backend/   IEHappyNews.sln
  src/IEHappyNews.Core            entities, DTOs, exceptions, URL normalizer, image inspector
  src/IEHappyNews.Infrastructure  EF Core DbContext + migrations, services, site provisioning, seed data
  src/IEHappyNews.Api             controllers, security, middleware, Program.cs (+ provision-site CLI)
  tests/IEHappyNews.Tests         xUnit unit + integration tests (disposable SQL Server database)
frontend/  Angular 21 (standalone, signals, SSR), Tailwind + hand-written vintage SCSS, Angular CDK drag & drop
  e2e/                            Playwright tests + screenshot capture
database/  IEHappyNews_schema.sql (idempotent migration script)
config/    new-site.example.json (template for launching another newspaper)
screenshots/
```

## Documentation

| Document | For |
|---|---|
| [LOCAL_SETUP.md](LOCAL_SETUP.md) | Running everything on a developer machine |
| [DATABASE_SETUP.md](DATABASE_SETUP.md) | Creating and migrating the SQL Server database |
| [DEPLOYMENT.md](DEPLOYMENT.md) | IIS or Azure App Service deployment, configuration and secrets |
| [NEW_CUSTOMER_SETUP.md](NEW_CUSTOMER_SETUP.md) | Launching another community's newspaper on the same installation |
| [ADMIN_USER_GUIDE.md](ADMIN_USER_GUIDE.md) | Plain-English guide for editors |
| [TEST_RESULTS.md](TEST_RESULTS.md) | What was tested and the actual results |

## Demonstration content

A fresh development database is seeded with **fictional** demonstration stories (36), each flagged `IsDemo`, labelled
"Sample" on the page, and linking to `https://example.com/demo/...` placeholders, plus a site-wide
"Illustrative edition" notice. Demo seeding is **off by default** (`Seed:DemoContent=false`) and must stay off in
production. Editors can remove all demo stories from *Website Settings → Demo Content*.

## Known limitations / remaining work

* Production hosting, DNS and TLS are not configured — they need hosting credentials and approval (see DEPLOYMENT.md).
* The Content-Security-Policy allows inline scripts because Angular's hydration/event-replay uses a small inline script.
* Email (new-submission alerts, forgotten passwords) stays off until the `Email__*` settings are filled in (see DEPLOYMENT.md).
