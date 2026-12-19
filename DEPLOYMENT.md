# Deployment

Two independently deployable pieces:

| Piece | What | Runs on |
|---|---|---|
| **API** | `backend/src/IEHappyNews.Api` (ASP.NET Core 10) | IIS (ASP.NET Core Module) or Azure App Service (Windows/Linux) |
| **Web** | `frontend/dist/frontend` (Angular SSR, Node 20+) | IIS with iisnode / HttpPlatformHandler, Azure App Service (Node), or any Node host |

Only the **Web** server is exposed to the internet. It renders pages and forwards `/api`, `/media`, `/sitemap.xml` and
`/robots.txt` to the API's private address, adding `X-Forwarded-Host/Proto/For` so the API knows which newspaper and
which visitor the request is for. The API trusts forwarded headers only from loopback (and `ForwardedHeaders:KnownProxies`).

> Nothing has been deployed. Production deployment and DNS changes require the owner's approval.

## 1. Build

```bash
cd backend
dotnet publish src/IEHappyNews.Api -c Release -o ../publish/api

cd ../frontend
npm ci
npm run build              # output: dist/frontend/{browser,server}
```

## 2. Configuration (environment variables or a secret store — never in source control)

### API

| Setting | Env var | Notes |
|---|---|---|
| Connection string | `ConnectionStrings__DefaultConnection` | least-privilege login (see DATABASE_SETUP.md) |
| Table schema | `Database__Schema` | only when sharing a database with another application (see *Sharing a database*); empty = `dbo` |
| Migrate on start | `Database__ApplyMigrationsOnStartup` | `false` when a DBA runs the SQL script |
| Setup token | `Setup__Token` | long random value used once to create the first admin; remove afterwards |
| Analytics hash key | `Analytics__HashSecret` | long random value; keep stable (changing it resets visitor estimates) |
| Uploads folder | `Storage__UploadsPath` | outside the web root; the app pool needs modify rights |
| Data-protection keys | `DataProtection__KeysPath` | persistent folder (cookies/CSRF survive restarts); back it up |
| Trusted proxies | `ForwardedHeaders__KnownProxies__0` | IP of the Web server if it is not on the same machine |
| Email server | `Email__Host`, `Email__Port` | any SMTP provider; port `587` (STARTTLS, default) or `465` |
| Email sign-in | `Email__Username`, `Email__Password` | from the provider; use an app password or API key, never a personal password |
| Email sender | `Email__From` | an address the provider allows you to send from |
| HTTPS redirect | `Https__Redirect` | `true` unless TLS terminates in front |
| Demo content | `Seed__DemoContent` | **must be `false`** in production |
| Environment | `ASPNETCORE_ENVIRONMENT` | `Production` |

A template is in [`appsettings.Production.example.json`](backend/src/IEHappyNews.Api/appsettings.Production.example.json).

### Web server

| Env var | Example |
|---|---|
| `PORT` | `4000` (IIS/Azure supply this automatically) |
| `API_INTERNAL_URL` | `http://localhost:5080` |
| `ALLOWED_HOSTS` | `iehappynews.com,www.iehappynews.com` (every newspaper's hostnames) |

See [`frontend/.env.example`](frontend/.env.example).

## 3a. IIS (single Windows server)

1. Install the **.NET 10 Hosting Bundle**, **Node.js 20+**, and **URL Rewrite** + **HttpPlatformHandler**.
2. **API site** — physical path `publish/api`, binding `http://localhost:5080` only (not public). App pool: *No Managed Code*.
   Set the environment variables in `web.config` (`<aspNetCore><environmentVariables>`) or the app pool.
3. **Web site** — physical path `frontend/dist/frontend`, public bindings for every newspaper hostname (443 with certificates).
   `web.config`:

   ```xml
   <configuration>
     <system.webServer>
       <handlers><add name="httpPlatformHandler" path="*" verb="*" modules="httpPlatformHandler" resourceType="Unspecified"/></handlers>
       <httpPlatform processPath="C:\Program Files\nodejs\node.exe" arguments="server\server.mjs"
                     stdoutLogEnabled="true" stdoutLogFile=".\logs\node" startupTimeLimit="60">
         <environmentVariables>
           <environmentVariable name="PORT" value="%HTTP_PLATFORM_PORT%"/>
           <environmentVariable name="API_INTERNAL_URL" value="http://localhost:5080"/>
           <environmentVariable name="ALLOWED_HOSTS" value="iehappynews.com,www.iehappynews.com"/>
         </environmentVariables>
       </httpPlatform>
     </system.webServer>
   </configuration>
   ```

4. Grant the API app-pool identity modify rights on the uploads and keys folders only.

## 3b. Azure App Service

* **API**: Windows or Linux App Service (.NET 10), VNet-integrated or with access restricted to the Web app's outbound IPs.
  Connection string in *Configuration → Connection strings*; other settings as App Settings (use `__` separators).
  Put `Storage__UploadsPath` and `DataProtection__KeysPath` on a mounted Azure Files share (`/mounts/...`).
* **Web**: Node 20 App Service, startup command `node server/server.mjs`, App Settings `API_INTERNAL_URL`
  (the API's private URL) and `ALLOWED_HOSTS`. Add the custom domains and managed certificates here.
* **Database**: Azure SQL Database (S0 is plenty to start), firewall limited to the API.

## 3c. Current test deployment: Netlify (website) + Azure (API)

| Piece | Where |
|---|---|
| Website | Netlify site `iehappynews` → https://iehappynews.netlify.app, built from branch `main` using [`netlify.toml`](netlify.toml) |
| API | Azure App Service `iehappynews-api` (Linux, .NET 10) on plan `tradealgo-plan`, resource group `TradeAlgoResource` |
| Database | Azure SQL `tradealgo-sql8892` / database `iehappynews`, contained login `iehappynews_app` (read/write only) |

* Netlify serves the Angular app client-side (`index.csr.html`) and proxies `/api/*`, `/media/*`, `/sitemap.xml` and
  `/robots.txt` to the API, so the browser sees a single origin. (Server-side rendering is only used on IIS/Azure Node hosting.)
* API settings live in *App Service → Configuration*: connection string `DefaultConnection`, `Setup__Token`,
  `Analytics__HashSecret`, `Storage__UploadsPath=/home/data/iehappynews/uploads`,
  `DataProtection__KeysPath=/home/data/iehappynews/keys`, `ForwardedHeaders__TrustAllProxies=true` (needed behind
  Netlify + App Service so visitor IPs, rate limits and analytics work), `Https__Redirect=false` (App Service *HTTPS only* is on),
  `Seed__ExtraDomains__0/1` = the Netlify and azurewebsites hostnames.
* Redeploy the API: `dotnet publish src/IEHappyNews.Api -c Release -o ../publish/api`, zip the **contents** with forward-slash
  paths (PowerShell `Compress-Archive` writes backslashes, which Linux App Service rejects), then
  `az webapp deploy -g TradeAlgoResource -n iehappynews-api --src-path api.zip --type zip`.
* Schema changes: run the regenerated `database/IEHappyNews_schema.sql` against `iehappynews` with an admin login
  (the app login cannot change the schema; `Database__ApplyMigrationsOnStartup=false`).

* **Check before the next API deployment:** `Storage__UploadsPath` and `DataProtection__KeysPath` were saved as
  `C:/Program Files/Git/home/data/...` (Git Bash rewrote the path), so uploads are stored inside `/home/site/wwwroot`, where a
  deployment can remove them. Copy both folders to `/home/data/iehappynews/`, then correct the settings. Set paths from
  PowerShell, or with `MSYS_NO_PATHCONV=1` in Git Bash.
* Deploy the API before the website when a change needs both. Reader attachments (`/api/public/submissions/with-files`) do;
  they need no database change.

### Sharing a database with another application

The newspaper can keep its tables in its own schema (`iehn`) inside another application's database, for example `ceustampsdb`.

1. Deploy an API version that supports `Database__Schema` and check the site still works.
2. Run `.\database\move-to-shared-database.ps1` from a computer the SQL server firewall allows. It creates the schema, copies
   and checks every row, and creates a login that can use only that schema. One transaction: if it fails, nothing is changed.
3. In *App Service → Environment variables*, save both together: `Database__Schema=iehn`, and the `DefaultConnection`
   connection string changed to the shared database with the new login's password.
   `Database__ApplyMigrationsOnStartup` must stay `false`.
4. Check the site, then remove the old database when you are sure. To go back, restore the two old settings.

Anything readers do between steps 2 and 3 stays in the old database, so do them one after the other.
Both applications then share one size limit, one performance limit and one set of backups: restoring the database
restores both. Migrations only support `dbo`, so future schema changes must be applied to `iehn` by hand
(`print-create-script` prints the current model).

## 4. First start in production

1. Deploy with `Setup__Token` set to a long random value.
2. Browse to `https://<domain>/wire-room/setup`, enter the token, create the administrator.
3. Remove `Setup__Token` (setup is disabled anyway once an admin exists).
4. Fill in *Website Settings*, add real stories, design the homepage, publish.

## 5. Email

Email is optional. With `Email__Host` and `Email__From` set (restart the API afterwards):

* every active administrator and editor is emailed when a reader submits a story;
* the sign-in page shows *Forgot your password?*, which emails a one-time code (15 minutes, one use, five attempts).

Without them both features stay off and everything else works as before. Failed emails never block a reader; they are
written to the API log. No database change is needed: codes are stored hashed in the existing `AspNetUserTokens` table.

## 6. Health and logs

* `GET /api/health` → `{"status":"ok","time":"..."}` (no database or version details).
* API logs: Serilog to console and `logs/iehappynews-YYYYMMDD.log` (rolling daily) — no passwords, tokens or IPs are logged.

## Low-cost hosting estimate

One small Windows VM or two Basic App Service plans + an S0 Azure SQL database comfortably serve tens of thousands of
daily visitors; pages are lightweight server-rendered HTML with self-hosted fonts and no third-party scripts.
