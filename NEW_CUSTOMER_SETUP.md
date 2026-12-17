# Launching a new community newspaper

One installation can host many newspapers. Each has its own domain, branding, content, ads, users and analytics,
completely isolated from the others by `SiteId`.

## 1. Describe the site

Copy [`config/new-site.example.json`](config/new-site.example.json) and edit it:

| Field | Meaning |
|---|---|
| `siteKey` | short unique id (letters, digits, dashes) |
| `websiteName`, `mastheadText` | name shown in the masthead |
| `primaryDomain`, `extraDomains` | every hostname that should show this paper (no `http://`) |
| `geographicArea`, `state`, `timeZone` | top bar text and the paper's local date (IANA zone, e.g. `America/Phoenix`) |
| `tagline`, `subtitle` | motto and sub-headline |
| `contactEmail` | shown on the contact page |
| `counties[].cities[]` | sections and city lists for the editors |
| `promoLinks` | footer links |
| `createHouseAds` | adds "Submit a story" / "Advertise with us" house ads |

## 2. Provision it

On the API server (same configuration/connection string as the running API):

```bash
cd publish/api
dotnet IEHappyNews.Api.dll provision-site --config C:\path\to\desertgoodnews.json
```

This creates settings, default categories, counties and cities, house ads, an empty homepage layout and the domain
records. It refuses to reuse an existing `siteKey` or hostname and never touches other sites.

## 3. Point the domain at the server

1. DNS: `A`/`CNAME` records for each hostname → the Web server (IIS) or the Azure Web app.
2. Add the hostnames to the Web server's bindings/custom domains and issue TLS certificates.
3. Add the hostnames to the Web server's `ALLOWED_HOSTS` environment variable and restart it.

> DNS and production changes should be made by the site owner or with their explicit approval.

## 4. Create the first editor

Open `https://<new-domain>/wire-room/setup` and enter the **setup token** (`Setup__Token`, or the one printed in the API
log). The token works once per site — only while that site has no administrator. That administrator can then add
editors under *Users*.

Accounts are per site: signing in on one newspaper's domain does not grant access to another newspaper, and an
administrator cannot see or change another site's data or users.

## 5. Brand it

In *Website Settings*: colours, masthead and body fonts, logo, About/Privacy/Terms/Advertise text, social and promo links,
SEO title/description, ad frequency and optional auto-archiving. No code changes are needed.
