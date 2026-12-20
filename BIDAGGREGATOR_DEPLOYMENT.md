# BidAggregator: deployment

BidAggregator's API lives in this repo, beside the newspaper's, but runs as **its own App Service app** on the same plan.

| Piece | Code | Runs on |
|---|---|---|
| API | `backend/src/BidAggregator.Api` (ASP.NET Core 10) | Azure App Service `bidaggregator-api`, plan `tradealgo-plan` (Linux), resource group `TradeAlgoResource` |
| Tests | `backend/tests/BidAggregator.Tests` | need SQL Server on `localhost` (they create a `BidAggregator_Tests` database) |
| Database | `database/bidaggregator/*.sql` | Azure SQL `tradealgo-sql8892`, database `iehappynews`, own schema `bidagg` and own login `bidagg_app` |
| Website | `frontend/` in the **bidaggregator** repo (Next.js) | Netlify site `bidaggregator` → https://bidaggregator.netlify.app |

Sharing the plan adds no monthly cost. The two apps are separate processes with separate settings, sign-ins and logs, so a
problem in one does not take the other down. Its tables are in the `bidagg` schema; it never reads or changes the newspaper's.

## First deployment

1. **Database.** Back up `iehappynews`. Then, signed in as the server administrator:
   - run `database/bidaggregator/bidagg_schema.sql` (safe to run again);
   - in `database/bidaggregator/create_app_login.sql`, replace the password with a long random one (do not commit it), then run it.
2. **API.** From this repo's root, in PowerShell, with the Azure CLI signed in (`az login`):

   ```powershell
   .\deploy\deploy-bidaggregator-api.ps1
   ```

   The first run creates `bidaggregator-api` on `tradealgo-plan`, turns on *HTTPS only* and *Always on*, and asks for:
   - the connection string: `Server=tcp:tradealgo-sql8892.database.windows.net,1433;Database=iehappynews;User Id=bidagg_app;Password=...;Encrypt=True;TrustServerCertificate=False`
   - the sender's name and postal address (printed on every notice);
   - the SMTP server. Leave it empty to test first: notices are then **saved, not sent**, in `/home/data/bidaggregator/outbox`.

   It creates the link secret itself. **Never change `App__Secret`**, or links already emailed stop working.
   If the name `bidaggregator-api` is taken, use `-AppName another-name`, and change the address in the website's `netlify.toml` to match.
3. **Check the API.** https://bidaggregator-api.azurewebsites.net/api/auth/me should answer **401**, not 500.
   If it fails to start, open *Log stream* on the app in the portal: it names the missing setting.
4. **First administrator.** In the portal, open the app → *SSH*, then:

   ```bash
   cd /home/site/wwwroot && dotnet BidAggregator.Api.dll create-admin you@example.com
   ```

   It prints the password once. If it reports a missing setting, the SSH session did not load the app's settings:
   check they are saved under *Environment variables*, restart the app, and open SSH again. (The demo logins in the README exist only on a developer's computer, never online.)
5. **Website.** Push the bidaggregator repo's `main`. Its `frontend/netlify.toml` forwards `/api/*` to the API.
   In Netlify, the site's *Base directory* must be `frontend`.
6. **Try it.** Sign in at https://bidaggregator.netlify.app/login. Under *Plan rooms*, add the plan room and its staff accounts and set
   the report prices; under *Firms*, import the COBID export.

## Later deployments

Run `.\deploy\deploy-bidaggregator-api.ps1` again. It only builds and uploads: settings already on the app are kept.
After a data model change, add a migration and regenerate `database/bidaggregator/bidagg_schema.sql`, then run it before deploying
(`Database__ApplyMigrationsOnStartup` stays `false`; the app's login cannot change the schema).

## Settings (App Service → Environment variables)

| Setting | Set by | Notes |
|---|---|---|
| `ConnectionStrings__DefaultConnection` | you, first run | login `bidagg_app` |
| `App__PublicUrl` | script | website address used in every emailed link |
| `App__Secret` | script | signs answer links; never change |
| `App__SenderAddress` | you, first run | name and postal address on every notice |
| `App__WebhookPassword` | script | for Postmark webhooks (delivery, opens, bounces, email replies) |
| `App__InboundAddress` | you, later | Postmark inbound address, if replies by email are wanted |
| `Email__Host`, `Email__Port`, `Email__Username`, `Email__Password`, `Email__From` | you | any SMTP provider; Postmark for tracking |
| `Email__SaveToFolder`, `Email__Folder` | script, if no SMTP | test mode: nothing is sent. Remove both once `Email__Host` is set |
| `Anthropic__ApiKey` | you, optional | sorts written replies; without it they all wait in *Replies* |
| `DataProtection__KeysPath` | script | `/home/data/bidaggregator/keys`, outside the app folder so deploys keep everyone signed in |
| `ForwardedHeaders__TrustAllProxies` | script | `true`, needed behind Netlify + App Service |
| `ASPNETCORE_ENVIRONMENT` | script | `Production` |

Before real firms are emailed: set up SPF, DKIM and DMARC for the sending domain, and remove `Email__SaveToFolder`.
