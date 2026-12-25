---
title: 'Task 01: Landing page and navigation'
status: 'Done'
description: >-
  Put a postcode search and real groups at the top of the landing page, and remove steps and visual
  obstacles between a visitor and the group map.
purpose: 'Spec for the first-visit experience of logged-out users.'
---

# Task 01: Landing page and navigation

## TL;DR

A first-time visitor sees groups near them after typing a postcode on the landing page and pressing one button.
Before, they saw "Velkommen", then a menu page, then a map.

## Before

- `Pages/Home/MobileLandingPage.razor` and `DesktopLandingPage.razor` open with a logo, photo and "Velkommen".
- `/groups` (`Features/Dashboard/GroupsHub.razor`) is a menu. Logged-out users can only use one of its two choices.
- The cookie notice is a large snackbar that covers the welcome text on mobile.
- "OPRET DIN PROFIL" is dark red on green.
- The viewport tag in `App.razor` blocks pinch zoom (`maximum-scale=1.0, user-scalable=no`).

## Steps

1. Add a hero with one sentence on what Mini Møder is, a postcode field and the button "Find grupper".
2. Let `/groups/discover` accept `?postnummer=8000`: centre the map there and sort the list by distance.
   `GroupSearchFilter` already has `Location` and `WithinRadiusKilometers`. Its radius filter uses `Group.Location`,
   which is empty for groups without one, so check that those groups are not silently dropped.
3. Below the hero, show up to three real groups with `GroupCard`. Hide the section when there are none.
4. Send logged-out users from `/groups` to `/groups/discover`, and point the landing page links there too.
5. Make the cookie notice a compact bar at the bottom that never covers the main button.
6. Fix the button contrast (WCAG AA, 4.5:1) and allow pinch zoom.
7. Give the landing page a title and description that name what parents search for: legegrupper, hjemmepasning, hjemmeundervisning.

## Choices made

- With a postcode and no radius, all groups are shown, nearest first. Groups without a location come last. The distance uses
  the group's postcode, not its address, so the order reveals nothing about where a group is.
- The map is centred on the postcode. The URL follows the postcode chosen in the search form.
- The landing page shows the three groups with the most active members. The page is static, so it has its own cards instead
  of `GroupCard`, and fetches the groups from `/landing-page/groups`.
- "Søg" is not in the menu on static pages, because searching for people requires a login.

## Done when

- A logged-out mobile user gets from `/` to a list sorted by distance by entering a postcode and pressing one button.
- An unknown or empty postcode shows all groups and a short message, not an error.
- Nothing overlaps the hero at 390x844.
- `PublicPagesTests` covers the `postnummer` parameter.
