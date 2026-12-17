# Test results

All results below come from runs on **2026-12-16** (Pacific time) on the development machine (Windows 10, .NET SDK 10.0.100, Node 24.14, SQL Server 2022 Developer, Chromium via Playwright). Nothing listed here was assumed or skipped.

## Summary

| Suite | Command | Result |
|---|---|---|
| Backend unit + integration (xUnit) | `cd backend && dotnet test` | **49 passed, 0 failed** (≈33 s) |
| Frontend end-to-end (Playwright, Chromium) | `cd frontend && npm run e2e` | **49 passed, 0 failed** — 17 functional tests + 32 screenshot captures (final run ≈1.2 min) |
| Frontend production build (SSR) | `npm run build` | Succeeds with no errors or warnings |
| NuGet vulnerability scan | `dotnet list package --vulnerable --include-transitive` | No vulnerable packages in any project |
| npm audit — production dependencies | `npm audit --omit=dev` | 0 vulnerabilities |
| npm audit — all dependencies | `npm audit` | Moderate advisories in build-time tooling only (`css-what`, `glob`, `minimatch` via the Angular/Tailwind toolchain); not shipped to the server or browser |

## Backend tests (49)

Integration tests host the real API (`WebApplicationFactory`) against a disposable SQL Server database, `IEHappyNews_Tests`, which is dropped and recreated each run. A second newspaper (`second.test`) is provisioned to test isolation.

| Area | Tests |
|---|---|
| URL normalization | equivalent URLs (www/m., ports, fragments, trailing slashes, `/amp`, `index.html`, tracking parameters, parameter order) collapse to one key; `http`/`https` copies collide |
| URL safety | rejects `javascript:`, `ftp:`, credentials, localhost, private IP ranges, `.local`, empty; adds `https://` when missing |
| Upload validation | PNG detected with real dimensions; executables, HTML and SVG with script rejected regardless of file name/content type; accepted files get random names and are served with `nosniff` |
| Bot detection & slugs | crawler, headless and curl agents flagged; a normal browser is not; slugs fold accents (`Café & Bakery` → `cafe-bakery`) |
| Authentication | anonymous admin API → 401; wrong password and unknown email give identical generic errors; setup cannot be repeated once an admin exists; state-changing requests need the CSRF token |
| Stories | create → published and in the public feed; archive → leaves feed, appears in Back Issues; restore; soft delete; scheduled stories hidden until their date; invalid URLs rejected |
| Duplicates | same article with `http://www.` and `utm_` parameters → 409 *"This article has already been published on …"*; confirming cannot override a live duplicate; a previously deleted URL requires explicit confirmation |
| Homepage layout | draft changes invisible to the public; `?preview=draft` works only for signed-in editors; publishing makes the change live; Set-as-Lead; unknown items rejected |
| Submissions | reader submission accepted with the exact thank-you text and not published automatically; approve → publish as story → appears publicly, status *Published*; reject and spam statuses; honeypot, forged tokens and too-fast posts store nothing |
| Click tracking | story redirect always goes to the stored URL (query-string URLs ignored), unknown id → `/`; raw vs valid counts (rapid repeat counted raw only); bot clicks never valid; CSV export |
| Advertisements | future start date → *Scheduled* and not on the homepage, clicks not counted until it runs; running ad redirects to its destination; `javascript:` destinations rejected |
| Multi-tenancy | each hostname gets its own site; site B cannot see site A's stories, nor redirect through A's story ids; unknown hostnames → 404; site A's admin cookie is refused on site B; site A's account cannot sign in on site B |

## End-to-end tests (17 functional)

Run against the API (`IEHappyNews_Dev`) plus the Node SSR server, using a local test editor account.

* **Public:** masthead, top bar (*Riverside & San Bernardino Counties*, date, *FREE ONLINE EDITION*), tagline, subtitle, full navigation, lead story, at least 6 ads, footer promo links; headline links use the redirect and open in a new tab with `rel=noopener`; redirect is not an open redirect; county and category pages; Back Issues search with an empty state; reader submission shows the exact thank-you message; `javascript:` submission refused; unknown page → HTTP 404; anonymous admin API refused.
* **Wire Room:** wrong password shows a generic alert; dashboard statistics and quick actions; duplicate URL warning while typing; create → archive → restore → delete a story through the UI; at least 6 ads with statistics; layout designer adds a section, autosaves the draft, keeps it after reload, removes it again; submissions queue; analytics page with a working CSV download.

## Screenshots (32)

Saved to [`screenshots/`](screenshots/) as JPEG:

* Public pages at **375, 768, 1366 and 1920 px**: `homepage-*`, `back-issues-*`, `submit-story-*`, `section-riverside-*`.
* Wire Room at **375 and 1366 px**: dashboard, stories, add story, advertisements, layout designer, submissions, analytics, settings.

## Issues found by testing and fixed

| Found by | Problem | Fix |
|---|---|---|
| SSR smoke test | every page fell back to client-side rendering (the Node server's own `X-Forwarded-For` header was rejected by Angular's SSR engine) | the engine now trusts the forwarded headers the server itself sets; hosts are still checked against `ALLOWED_HOSTS` |
| Screenshot review | masthead "ears" overlapped the title at 1366 px; photos in two-column stories were very tall; a 1 px horizontal scroll on phones (coupon starburst) | title sized and padded to clear the ears; story photos capped at 280 px; starburst moved inside the edge |
| API smoke test | dates were serialized without a time zone (`Z`) | UTC value converters on all `DateTime` columns |
| Unit test | slugs dropped accented letters (`Café` → `caf`) | accents are folded before slugging |
| Integration test setup | the first run of the fixture used the development database: `Program.cs` reads configuration before the test override applied. It provisioned an empty test site there before failing (no stories, users or analytics were written). | the stray rows were removed from `IEHappyNews_Dev`; the fixture now passes settings as environment variables **and** aborts if the live connection is not the `_Tests` database |

## Not covered by automated tests

* Visual comparison is manual (screenshots reviewed by eye), not pixel-diffed.
* Drag-and-drop is exercised through the same draft-save code path via buttons; pointer dragging itself was not automated.
* Browsers other than Chromium were not run.
* No load/performance testing.
* No production deployment has been made, so nothing was tested on IIS/Azure.
