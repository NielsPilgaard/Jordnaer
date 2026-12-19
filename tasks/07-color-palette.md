---
title: 'Task 07: New color palette'
status: 'Done'
description: >-
  Replace the muted olive, beige, brown and pale blue with clearer colors, and make buttons and small text readable.
  Keeps yellow and navy as the recognisable brand colors.
purpose: 'Spec for the new color palette and its rollout.'
---

# Task 07: New color palette

## TL;DR

Yellow and navy work. Olive, beige, brown and pale blue make the site look dull, and white text on our yellow and olive
buttons is hard to read. Change those colors in one place, so every page follows. Do this before
[task 08](08-group-and-profile-pages.md), and preferably before [task 01](01-landing-page-and-navigation.md).

Mockups of the options: [colors and pages](https://claude.ai/artifact/9max8UcoaEiRy9tHYkZh3W) (private to the owner until shared).

## Current state

- White on yellow (`#dbab45`, our `Primary`) has a contrast of 2.1:1, and white on olive (`#878e64`, `Secondary` and
  `Success`) has 3.5:1. Normal text needs 4.5:1 (WCAG AA).
- `Secondary` and `Success` are the same color, and so are `Primary` and `Warning`. A warning looks like a normal button.
- About 45 files use the brand colors. Many hardcode hex values or inline styles instead of using `JordnaerPalette`, and
  `UserCard.razor` uses a blue (`#5B9BD5`) that is not in the palette at all.

## Decision: A, Sommereng

Chosen on 2026-12-19. B and C are kept here as background.

| Role | Today | **A. Sommereng (chosen)** | B. Bærbusk | C. Let opfriskning |
|---|---|---|---|---|
| GLÆDE | `#dbab45` | `#F5B335` | `#F9C440` | `#dbab45` |
| MØDE, text | `#41556b` | `#22384F` | `#2B3350` | `#41556b` |
| RO | `#878e64` | `#2F7D5B` | `#BFE3D0` | `#3A7A66` |
| MØDE red, accent | `#673417` | `#A93A21` | `#A8326B` | `#B5472F` |
| OMSORG, light surface | `#cfc1a6` | `#FFF1D2` | `#FBE6EF` | `#FBF1DC` |
| LEG | `#a9c0cf` | `#7CC4E8` | `#A9D8F0` | `#8CC3DE` |
| Main button | Yellow, white text | Green, white text | Berry, white text | Green, white text |
| Button contrast | 2.1:1 | 5.0:1 | 6.3:1 | 5.1:1 |

A is clearly brighter, but still looks like Mini Møder next to the bees and the yellow "i" in the logo.

The finished colors, including the lighter tints and message colors, are in the [design system](../docs/DESIGN_SYSTEM.md).

The logo contains the old olive and brown. It should get matching colors, including in the app icons, share images and
emails. That can come later, but the old logo will look slightly off until then.

## Design rules

- One main button per view, in the main button color. Other actions are outlined or plain text.
- Yellow is for surfaces, pictures and highlights, with navy text on top. Never white text on yellow or on LEG.
- Colored text only in MØDE, RO or the accent, never in yellow or LEG.
- `Success`, `Warning` and `Error` each get their own color, so a message never looks like a button.
- White stays the page background. The light surface color is for bands and highlighted boxes, not whole pages.

## Steps

1. Change the values in `JordnaerPalette.cs` and the `--color-*` variables in `app.css`. Rename the constants after their
   role, for example `Joy` and `Calm`, since `GreenBackground` and `RedHeader` describe the old colors.
2. Update `JordnaerTheme`: the main button color becomes `Primary`, with separate `Success` and `Warning` colors. `Primary`
   is also used for things that should stay yellow, such as initials, so go through the uses (about 75) instead of only
   swapping the value.
3. Replace hardcoded brand hex values in Razor, CSS and `leaflet-interop.js` with the palette or the CSS variables. The
   biggest are `TopBar.razor`, `account-forms.css`, `UserDashboard.razor` and the landing pages.
4. Email cannot use CSS variables, so let `EmailTemplate.cs` and `EmailContentBuilder.cs` read from `JordnaerPalette`.
   Email buttons have white text on yellow today, and `EmailTemplateTests.cs` expects that color.
5. Add a unit test that calculates the contrast of every text and background pair in the theme and fails below 4.5:1.
6. Update `docs/DESIGN_SYSTEM.md`. It currently recommends white text on yellow and green.

## Done when

- The contrast test passes.
- No brand color is hardcoded outside `JordnaerPalette.cs` and `app.css`, except the logo files.
- The landing page, dashboard, search, chat, login and an email have been checked on phone and desktop, with before and after
  screenshots in the PR.

## Out of scope

Dark mode, new fonts and new layouts.
