---
title: 'Task 11: Redesign Søg, Grupper and Opslag'
status: 'Built, in review'
description: >-
  Give the three browse pages the look of the landing page, merge the group and post pages that are split today, and put
  home-educating and home-raising families first.
purpose: 'Spec for the redesign of the family search, group and post pages, including the category changes it needs.'
---

# Task 11: Redesign Søg, Grupper and Opslag

## TL;DR

These pages open with a large grey search form, and the results come after it. Replace that with a colored band, a short search
bar and results right away. Grupper becomes one page instead of three, and Opslag one instead of two. The category "Hjemmeskole"
is renamed "Hjemmeundervisning", and "Hjemmepasning" is added.

Mockups: [clickable, desktop and phone](https://claude.ai/artifact/SMRnTo99K4p2NUmACtgPZV) (private to the owner until shared).

## Who it is for

Parents who teach or look after their children at home and want a network, the same audience as
[HJEM](https://www.hjemlo.dk). Playdates are one use among several. In practice:

- Hjemmeundervisning and Hjemmepasning come first in lists, texts and examples.
- Cover school-age children and teenagers, not only toddlers.
- Show the parents and what they are looking for before their children's ages.

## Decisions

Decided on 2026-12-26.

| Topic | Decision |
|---|---|
| Colors | Full-strength bands: Grupper `Joy`, Søg `Play`, Opslag `Care`. Pages about one group or person keep the paler header |
| Grupper | One page at `/groups`. `/groups/discover` and `/groups/my-groups` redirect to it |
| Opslag | Search is part of `/posts`. `/posts/search` redirects to it |
| Categories | Rename Hjemmeskole to Hjemmeundervisning, and add Hjemmepasning |
| Map | Only on Grupper. Søg and Opslag use a postcode and a distance instead of the radius map |
| Text | Open Sans Medium for body text on these pages, because Light is hard to read on the bands |

## Steps

One PR each, in this order.

### 1. Categories

- Add a migration that renames `Hjemmeskole` in place, so profiles, groups and posts keep their category.
- The same migration adds `Hjemmepasning`, but only if the table already has rows. `InsertCategoriesAsync` skips seeding when it
  finds any category, so an unconditional insert leaves a new database with only that one.
- Update the seed list in `DatabaseInitialyzer.cs`.
- Check the category names in production first. They may differ from the seed list.
- Nobody is moved to Hjemmepasning automatically.

### 2. Shared parts

- `PageBand`: heading, short text, content, wavy bottom edge, and the bees from `bier.png` as decoration.
- `CategorySelector` for filters and `CategoryTags` for labels. Icon and order come from one lookup by name, and so does the color
  of labels. Unselected filters share one color. Unknown names look like Andet and come last.
- Give the top bar a white background, the logo, and the page's color behind the current link. The phone menu is
  [task 10](10-mobile-bottom-bar.md).
- Describe the bands and chips in `docs/DESIGN_SYSTEM.md`, including when to use full-strength color.

### 3. Grupper

- **Search:** postcode, name and categories, updating as you type like today. Keep `?postnummer=`.
- **Dine grupper:** logged-in users only, from `GetSlimGroupsForUserAsync`. Groups with pending requests come first, then
  memberships, then requests awaiting an answer. Show three, and "Vis alle" for the rest. Hide the section if there are none, but
  keep "Opret gruppe" visible.
- **Distance:** add it to `GroupSlim`, measured from `ZipCodeLocation` and never from `Location`, which can be an exact address.
  Show "Samme postnummer" for 0 km, and nothing without a postcode.
- **Map:** beside the list on desktop, and behind a Liste/Kort switch on phones. Hovering over or focusing a card highlights its
  pin.
- **HJEM:** keep the markers from `IHjemGroupProvider` on the map, as today. No separate text about HJEM.
- **Links:** update every internal link to `/groups`, including the landing page form in `site/`, the sitemap and the E2E tests.
  Inside Blazor, an old link to `/groups/discover` would open a group named "discover".
- **Redirects:** permanent, on the server, and keep the query string. `/groups` must work logged out.
- Remove `GroupsHub`, `MyGroups` and `GroupSearchResultComponent`, which is already unused.

### 4. Søg

- Show results on load, using the postcode on your profile. Update them when a filter changes, instead of on a button, and drop
  the message that counts results.
- Replace the two age fields with five groups: 0-2, 3-5, 6-9, 10-12 and 13-17. Picking two selects everything between them.
- **Fix the age filter:** `ApplyChildFilters` checks the minimum and maximum separately, so a family with children aged 2 and 13
  matches 6-9. One child must be within the range.
- Name and gender move under "Flere filtre".
- Cards show categories, a short text, the children and "Skriv til {fornavn}". Add the user's id and the first 160 characters
  of their description, as plain text, to `UserDto`. The button uses `OpenChat`, which needs the id.
- `/users` still requires login, and dates of birth are never shown.

### 5. Opslag

- Merge search into the feed: beside it on desktop, and behind a "Søg i opslag" button on phones. Without filters, keep today's
  feed and "Vis flere opslag".
- Show posts as speech bubbles, colored by their first category. `PostDetail` uses the same card, so check it too.
- "Skriv til {fornavn}" is shown to logged-in users, on other people's posts. Share, edit and delete stay.
- Logged-out visitors see a short login link in place of the form.
- Remove the `MapSearch` flag and `MapSearchFilter` when neither Søg nor Opslag uses them.

## Keep

- Ads, in the results where they are shown today. They are missing from the Søg mockup.
- Saved searches and scroll position when you go back, and paging on Søg.
- The search counters. Søg will count more searches once it updates live, so note the date when comparing.

## Done when

- Old addresses redirect with their query string, and no internal link points to them.
- Tests cover the age filter, the distance (including that it never uses the address), and the category migration on both an
  empty and a filled database.
- `PublicPagesTests`, `GroupSearchTests` and `LandingPageTests` pass with the new addresses.
- At 390 px wide, the heading and search fields are visible without scrolling.
- Everything works with keyboard only, text contrast is at least 4.5:1, and selected filters are not marked by color alone.
- Empty results, no picture, no description, long names and logged-out visitors have been checked on each page.
- Each PR has before and after screenshots on phone and desktop.

## Out of scope

Posts inside groups, the group and profile pages, the dashboard, sorting options, and comments or likes on posts.
