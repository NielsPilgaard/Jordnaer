---
title: 'Task 09: Static pages in Astro'
status: 'In progress'
description: >-
  Build the logged-out landing page and the pages with fixed text as static HTML with Astro, served by the
  existing ASP.NET app on the same domain. Pages that show data from the database stay in Blazor.
purpose: 'Spec for moving the static pages out of Blazor, and for the asset fixes that speed up the remaining pages.'
---

# Task 09: Static pages in Astro

## TL;DR

A visitor on a phone waited 7-8 seconds for the main content, because every page loaded all of Blazor, MudBlazor and the map.
Cutting the assets every page loads (step 1) brought that down to 3 seconds on `/` and `/about`. The five pages with fixed
text and the landing page are now built in Astro (steps 2-4), and ASP.NET serves them in the same container and on the same
domain. Left: measure in production after the deploy.

## Current state

Mobile Lighthouse against production, before step 1 (2026-12-20, one run) and after (2026-12-24, median of three runs):

| Page | Performance | SEO | Largest Contentful Paint |
|---|---|---|---|
| `/` | 61 → 94 | 92 → 92 | 7.6 s → 3.0 s |
| `/about` | 62 → 95 | 100 → 100 | 7.9 s → 2.8 s |
| `/groups/discover` | 61 → 80 | 100 → 100 | 8.3 s → 5.2 s |

Measured on a local server, the Astro version of `/about` scores 100 with a Largest Contentful Paint of 0.9 s. The new `/`
scores 100 in performance, SEO and accessibility, with 1.4 s (median of three runs).

Blazor already prerenders the HTML, so search engines can read the pages. The gain is mainly speed.

## Decision: same domain, same container

Skoleoverblikket and Kupro have a static site on the main domain and the app on `app.`. Mini Møder does not copy that:

- Group pages, and later the [local pages](06-local-pages.md), bring in search traffic. They come from the database, so they
  stay in Blazor, and they belong on the main domain.
- Moving the app would affect logins, the Facebook and Google redirect addresses, and links in emails already sent.
- One container means no new service, routing rules or deployment.

## Scope

| Page | Where | Why |
|---|---|---|
| `/` logged out | Astro | First impression. Design comes from [task 01](01-landing-page-and-navigation.md) |
| `/` logged in | Blazor | Dashboard |
| `/about`, `/privacy`, `/terms`, `/operation`, `/how-do-i/delete-my-user` | Astro | Fixed text |
| `/contact`, `/partner-contact` | Blazor | Send email through the app |
| `/partnere`, `/groups/*`, `/posts/*` | Blazor | Data from the database |

All URLs stay the same.

## Steps

### 1. Lighter assets on every page

- [x] Serve MudBlazor and MudExtensions compressed. `App.razor` links to their plain URLs, because SDK 11.0.100 publishes no
      compressed variant for the fingerprinted ones. `MudBlazor.min.css` goes from 611 KB to 41 KB.
      `PageAssets_AreServedCompressed` guards it.
- [x] Load Leaflet and Cropper only when a map or an image cropper is shown. `js/asset-loader.js` does this, also for Quill.
      `LazyMapTests` covers slow and failed loads, and leaving the page while Leaflet loads.
- [x] Convert the four fonts from TTF to WOFF2. Together they go from 606 KB to 254 KB, with all characters kept.
- [x] Add `<link rel="canonical">` to `MetadataComponent`, without the query string. `og:url` uses the same address.
- [x] Deploy, run Lighthouse again and add the numbers above.

### 2. Astro project

- [x] Create `site/` with static output and no client framework. `/about` is the first page, so the layout has real content.
- [x] Move the color and font variables from `app.css` to a file of their own that both the app and `site/` import:
      `wwwroot/css/variables.css`. `site/` uses the app's `wwwroot` as its `publicDir`, so fonts and images are shared too.
- [x] Build a layout with header, footer, page title, description, canonical link and share image. Allow pinch zoom.
- [x] Build the site in a Node stage in the `Dockerfile`, before `dotnet publish`. CSS, JS and images go in `wwwroot/_astro`,
      so they get compressed. The HTML goes in `StaticPages`, outside `wwwroot`, so each page has only one URL.
- [x] Build `site/` before the tests in `website_backend_ci.yml` and `website_cd.yml`, and add `site/**` to the CI paths.
- [x] Describe in `AGENTS.md` how to build the site locally. If the HTML is missing, the app logs an error at startup.

### 3. Pages with fixed text

- [x] Move the five pages, add an endpoint for each, and delete the Razor versions. See `StaticPageEndpoints`.
- [x] Show the cookie notice and count visits on static pages, see "Details that are easy to miss".
- [x] Build `site/` in `website_frontend_ci.yml` too, since its tests start the app.
- [x] Serve the HTML compressed. The app does not compress HTTPS responses today, but these pages hold no secrets, so it is safe here.
- [x] Make links to these pages from Blazor do a full page load, for example with `Target="_top"`. Otherwise the Blazor router
      matches `/about` to `/{userName}` and looks for a profile. The links are in `Footer.razor`; those in `CookieBanner.razor`
      already open a new tab.

### 4. Landing page

- [x] Build the design from task 01 in Astro, as one responsive page instead of separate mobile and desktop versions.
- [x] After authentication, answer `GET /` with the static page when the visitor is logged out. Otherwise continue to Blazor.
      Send `Cache-Control: private, no-cache`, so a cached landing page never replaces the dashboard.
- [x] In `MainLandingPage.razor`, replace the logged-out part with a forced reload of `/`. It is still reached when a
      logged-out visitor clicks "Hjem" on a Blazor page. Remove the `OutputCache` attribute, which has no effect today.
- [x] Add a small cached endpoint that returns up to three real groups with name, picture, postcode area and member count.
      The page fetches them after load, and hides the section if there are none or the call fails.
- [ ] Deploy, run Lighthouse against production and add the numbers above.

## Details that are easy to miss

- **Visits:** `jordnaer_visits_total` is counted in `MainLayout.razor` once Blazor has started. Static pages must count visits
  too, with a small script that calls an endpoint. Otherwise the [funnel](index.md#measuring) loses its first step.
  Static pages only count visitors who come from another site, and Blazor leaves out visitors who come from a static page, so
  moving between them is one visit. `VisitTests` guards it.
- **Cookie notice:** it must also appear on static pages, and share the `cookie-consent` key in local storage with the app,
  so nobody has to accept twice.
- **Header:** a static page does not know whether the visitor is logged in. Show the same links to everyone ("Hjem", "Grupper",
  "Opslag"), and "Opret konto" only on the landing page.
- **Posts:** links to posts are behind the `Posts` feature flag, which is on in production. Static pages cannot read it, so
  turning the flag off also means editing `site/`.

## Done when

- `/` and `/about` score at least 95 in Lighthouse performance on mobile, with Largest Contentful Paint under 2.5 s.
- The static pages load neither Blazor nor MudBlazor, and open no SignalR connection.
- Logged-in users get the dashboard on `/`, also right after logging in and after logging out and in again.
- Every link to a static page works from both a static page and a Blazor page.
- `PublicPagesTests` covers `/` logged out and logged in, and each static page.
- Visits are still counted, and the cookie notice is shown only until it is accepted.
