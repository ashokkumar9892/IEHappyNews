# BidAggregator: deployment

BidAggregator's API is part of the IE Happy News API. It runs **inside the `iehappynews-api` app**, under `/api/bid`.
There is no separate Azure app.

| Piece | Code | Runs on |
|---|---|---|
| API | `backend/src/BidAggregator.Api` (a library), loaded by `backend/src/IEHappyNews.Api` | Azure App Service `iehappynews-api`, resource group `TradeAlgoResource` |
| Tests | `backend/tests/BidAggregator.Tests` | need SQL Server on `localhost` (they create a `BidAggregator_Tests` database) |
| Database | `database/bidaggregator/*.sql` | Azure SQL `tradealgo-sql8892`, database `iehappynews`, own schema `bidagg` |
| Website | `frontend/` in the **bidaggregator** repo (Next.js) | Netlify → https://bidaggregator.netlify.app, which forwards `/api/*` to `iehappynews-api/api/bid/*` |

How it stays out of the newspaper's way:
- All its endpoints are under `/api/bid`. Those requests skip the newspaper's "which site is this" lookup.
- It has its own sign-in cookie (`.BidAgg.Auth`) and its own user tables (`bidagg` schema). Newspaper staff and BidAggregator
  users are separate; signing in to one does not sign you in to the other.
- Its settings all start with `BidAggregator__`. If they are missing or wrong, BidAggregator switches itself off
  (`/api/bid/...` answers 404) and the newspaper starts normally. The reason is written in the app's log at start-up.

## Deploy (first time and every time)

1. **Database (first time only).** If not done yet, as the server administrator run `database/bidaggregator/bidagg_schema.sql`
   (safe to run again), then give the newspaper's login access to the schema:

   ```sql
   GRANT SELECT, INSERT, UPDATE, DELETE ON SCHEMA::bidagg TO iehappynews_app;
   GRANT UPDATE ON OBJECT::bidagg.InvoiceNumbers TO iehappynews_app;
   ```

   (Use the user name from iehappynews-api's connection string if it is not `iehappynews_app`.)
2. **API.** From this repo's root, in PowerShell, with the Azure CLI signed in (`az login`):

   ```powershell
   .\deploy\deploy-api.ps1
   ```

   It adds any missing `BidAggregator__` settings to iehappynews-api (copied from the old `bidaggregator-api` app if it
   still exists, otherwise created), then builds and uploads the API. **This restarts the newspaper API** for a few seconds.
3. **Check.**
   - https://iehappynews-api.azurewebsites.net/api/health → ok (newspaper still fine)
   - https://iehappynews-api.azurewebsites.net/api/bid/auth/me → **401** (BidAggregator is on). 404 means it switched itself
     off: open *Log stream* on iehappynews-api and look for "BidAggregator is off".
4. **First administrator (first time only).** Portal → iehappynews-api → *SSH*:

   ```bash
   cd /home/site/wwwroot && dotnet IEHappyNews.Api.dll bidagg-create-admin you@example.com
   ```

   It prints the password once. (The demo logins in the bidaggregator README exist only on a developer's computer.)
5. **Website.** Push the bidaggregator repo's `main`; Netlify rebuilds. Then sign in at https://bidaggregator.netlify.app/login.
6. **Remove the old app** once step 5 works. It is no longer used, and deleting it cannot be undone:

   ```powershell
   az webapp delete -g TradeAlgoResource -n bidaggregator-api
   ```

After a BidAggregator data model change: add a migration, regenerate `database/bidaggregator/bidagg_schema.sql`, run it, then deploy.

## Settings on iehappynews-api (App Service → Environment variables)

| Setting | Notes |
|---|---|
| `BidAggregator__App__PublicUrl` | website address used in every emailed link (`https://bidaggregator.netlify.app`) |
| `BidAggregator__App__Secret` | signs answer links; **never change** once notices have gone out |
| `BidAggregator__App__SenderAddress` | name and postal address printed on every notice; replace the placeholder |
| `BidAggregator__App__WebhookPassword` | for Postmark webhooks (delivery, opens, bounces, email replies) |
| `BidAggregator__App__InboundAddress` | Postmark inbound address, if replies by email are wanted |
| `BidAggregator__Email__Host`, `__Port`, `__Username`, `__Password`, `__From` | any SMTP provider; Postmark for tracking |
| `BidAggregator__Email__SaveToFolder`, `BidAggregator__Email__Folder` | test mode: notices are saved in `/home/data/bidaggregator/outbox`, not sent. Remove both once `Email__Host` is set |
| `BidAggregator__Anthropic__ApiKey` | optional; sorts written replies |
| `BidAggregator__ConnectionStrings__DefaultConnection` | optional; without it BidAggregator uses the newspaper's connection string |

Before real firms are emailed: set up SPF, DKIM and DMARC for the sending domain, and remove `BidAggregator__Email__SaveToFolder`.

## Running locally

Start the IE Happy News API (`dotnet run --project backend/src/IEHappyNews.Api`, port 5080). `appsettings.Development.json`
turns BidAggregator on with demo data. Then run the bidaggregator website (`npm run dev` in its `frontend/`), which forwards
`/api/*` to `http://localhost:5080/api/bid/*`.
