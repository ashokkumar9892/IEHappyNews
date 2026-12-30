# TakeoffXpress: deployment

TakeoffXpress's API is part of the IE Happy News API, the way BidAggregator is. It runs **inside `iehappynews-api`**, under
`/api/takeoff`. There is no separate Azure app or database.

| Piece | Code | Runs on |
|---|---|---|
| API | `backend/src/TakeoffXpress.Api` (a library), loaded by `backend/src/IEHappyNews.Api` | Azure App Service `iehappynews-api` |
| Tests | `backend/tests/TakeoffXpress.Tests` | need SQL Server on `localhost` (they create a `TakeoffXpress_Tests` database) |
| Database | `database/takeoffxpress/takeoff_schema.sql` | Azure SQL, database `iehappynews`, own schema `takeoff` |
| Plans | PDF files | `/home/data/takeoffxpress/plans` on the App Service |
| Website | `frontend/` in the **takeoffXpress** repo (Next.js) | Netlify, which forwards `/api/*` to `iehappynews-api/api/takeoff/*` |

It has its own accounts and sign-in cookie, and its settings all start with `TakeoffXpress__`. If `TakeoffXpress__App__PublicUrl`
is missing, it is off (`/api/takeoff/...` answers 404) and the other applications run as before.

## First deployment

1. **Database.** As the server administrator run `database/takeoffxpress/takeoff_schema.sql` (safe to run again), then:

   ```sql
   GRANT SELECT, INSERT, UPDATE, DELETE ON SCHEMA::takeoff TO iehappynews_app;
   ```

   (Use the user name from iehappynews-api's connection string if it is not `iehappynews_app`.)
2. **Website.** Create a Netlify site from the takeoffXpress repo with base directory `frontend`. Note its address.
3. **API.** In PowerShell, signed in with `az login`, from this repo's root:

   ```powershell
   .\deploy\deploy-api.ps1 -TakeoffSiteUrl https://YOUR-SITE.netlify.app
   ```

   It adds the missing `TakeoffXpress__` settings, then builds and uploads the API. **This restarts the newspaper and
   BidAggregator** for a few seconds. Without `-TakeoffSiteUrl`, TakeoffXpress stays off.
4. **Check.** `https://iehappynews-api.azurewebsites.net/api/takeoff/auth/me` answers **401**. 404 means it is off: look for
   "TakeoffXpress is off" in the log stream.
5. **First administrator.** Portal, iehappynews-api, *SSH*:

   ```bash
   cd /home/site/wwwroot && dotnet IEHappyNews.Api.dll takeoff-create-admin you@example.com
   ```

   It prints the password once. Sign in, choose your own under **Change password**, then add the supply house and the checker on the **Setup** page.
6. **Counting programs.** Add the three API keys below. Setup shows which ones are ready.
7. **Incoming email.** In Postmark, make an inbound stream with the webhook
   `https://postmark:WEBHOOK_PASSWORD@iehappynews-api.azurewebsites.net/api/takeoff/webhooks/postmark`
   (the password is in `TakeoffXpress__App__WebhookPassword`). Put the stream's address, or your own address that forwards to
   it, in `TakeoffXpress__App__InboundAddress`. Postmark accepts up to 35 MB of attachments; bigger sets go in through *Add plans*.
8. **Outgoing email.** Set the `Email__` settings and remove `TakeoffXpress__Email__SaveToFolder`. Set up SPF, DKIM and DMARC first.

## Updating

If `takeoff_schema.sql` has changed, run it on the live database **before** deploying the API. It can be run again safely, it only adds,
and the API that is still running keeps working. Then deploy the API, then push the website.

Jobs counted room by room (the first version) are shown as whole-house totals. They have to be counted again before they can be approved.

`Recipes` and `Materials` in the `takeoff` schema are from the first version and are no longer used.

## Settings on iehappynews-api

| Setting (each starts with `TakeoffXpress__`) | Notes |
|---|---|
| `App__PublicUrl` | website address; used in emails to checkers |
| `App__WebhookPassword`, `App__InboundAddress` | incoming email |
| `Anthropic__ApiKey` | Claude. Without it, BidAggregator's key (`BidAggregator__Anthropic__ApiKey`) is used |
| `OpenAI__ApiKey`, `Gemini__ApiKey` | the other two programs |
| `Anthropic__Model`, `OpenAI__Model`, `Gemini__Model` | optional; default `claude-opus-5-6`, `gpt-6.3-astra`, `gemini-4-carbon` |
| `Storage__PlansPath` | where plans are kept. It must be under `/home`, outside `/home/site/wwwroot`, or a deployment can delete them |
| `Email__Host`, `__Port`, `__Username`, `__Password`, `__From` | any SMTP provider |
| `Email__SaveToFolder`, `Email__Folder` | test mode: emails are saved as files, not sent |

Plans are sent to Anthropic, OpenAI and Google to be counted. The plans, the approved count and the job details then go to one of them to make the lists. Claude Opus 5.6 needs 30-day data retention on the Anthropic
account. Tell the supply house and contractors this before the pilot.

## Backups

- **Database:** Azure SQL's automatic backups cover the `takeoff` schema with the rest of the database.
- **Plans:** these are files, so SQL backups do **not** include them. Turn on App Service backups for `iehappynews-api`
  (Portal, *Backups*) and check that `/home/data` is included, or copy the plans folder to a storage account on a schedule.

## Running locally

`dotnet run --project backend/src/IEHappyNews.Api` (port 5080), then `npm run dev` in takeoffXpress's `frontend/` (port 3001).
With no API keys, three **demo counters** give made-up numbers. They exist only in Development.

Tests: run one project at a time. Together they compete for SQL Server memory (measured on a 16 GB computer: about 80 seconds
one after the other, almost 10 minutes at once).

```powershell
dotnet test backend/tests/TakeoffXpress.Tests
```

After a data model change:

```powershell
cd backend
dotnet ef migrations add NAME -p src/TakeoffXpress.Api -s src/TakeoffXpress.Api -o Data/Migrations
dotnet ef migrations script --idempotent -p src/TakeoffXpress.Api -s src/TakeoffXpress.Api -o ../database/takeoffxpress/takeoff_schema.sql
```
