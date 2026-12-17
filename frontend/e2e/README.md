# End-to-end tests (Playwright)

Run against a **local** stack only — never production.

1. Start the API: `cd backend/src/IEHappyNews.Api && dotnet run --launch-profile http` (uses the `IEHappyNews_Dev` database).
2. Build and start the web server: `cd frontend && npm run build && npm run serve:ssr:frontend`.
3. Set credentials for a local Wire Room account (choose any values; they are not stored in the repo):

   ```bash
   export E2E_ADMIN_EMAIL=e2e-editor@example.com
   export E2E_ADMIN_PASSWORD='Choose-A-Local-Password-1'
   # Only on a brand-new database with no administrator: the token printed in the API log
   export E2E_SETUP_TOKEN=XXXXXXXXXXXXXXXXXXXXXXXX
   ```

4. `npm run e2e` — functional tests plus screenshots written to `../screenshots` (375, 768, 1366, 1920 px).

The tests create and then delete their own stories and leave the published homepage as they found it.
Reader submissions created by the tests stay in the Pending queue, marked with "E2E" headlines.
