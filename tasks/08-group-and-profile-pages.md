---
title: 'Task 08: Redesign the group and profile pages'
status: 'In progress'
description: >-
  Rebuild the public group page and profile page around one clear header and one main action, with content in the order
  a visiting parent needs it. Profiles, members and family search require login.
purpose: 'Spec for the group and profile page redesign.'
---

# Task 08: Redesign the group and profile pages

## TL;DR

These two pages are where a parent decides whether to join a group or write to someone. Today they are stacks of grey boxes
with competing buttons. Give each page a colored header with one main button, and put the rest below as plain sections.
Build it with the colors from [task 07](07-color-palette.md).

Mockups: [colors and pages](https://claude.ai/artifact/9max8UcoaEiRy9tHYkZh3W) (private to the owner until shared).

## Decision: what can people see without logging in?

Decided on 2026-12-19, and built in a separate PR ahead of the redesign. The redesign must keep these rules.

| Content | Logged out | Logged in |
|---|---|---|
| Group name, picture, description, postcode area, member count | Yes | Yes |
| Names and pictures of group members | No, only the count | Yes |
| Family search (`/users`) | No, sent to login | Yes |
| Parent's profile | No, sent to login | Yes |
| Children | No | Name, photo, age and description |
| Exact date of birth | Never | Never |

## Current state

**Group page** (`GroupDetails.razor`)

- The top row mixes back, share, chat, join, leave, invite and edit, in up to four colors and all equally prominent.
- The page header is `GroupCard`, the card from search. It is small, sits in a sidebar, and links to the page you are on.
- On a phone, the map, website and members come before the description and posts.
- Members without a picture all get the same grey silhouette instead of an initial.
- Logged-out visitors meet a dashed box saying "Lukket Gruppe", which sounds like a rejection.

**Profile page** (`PublicProfile.razor`)

- One box with a picture and text, and then the children. Nothing shows what you have in common.
- The message button is at the top, away from the person.
- Missing locations show as "Ikke angivet", and the search engine text starts with "Beskrivelse af".

## Design

Shared by both pages:

- **Header** across the full width in a light brand color: picture or initial, name in Cherry Bomb One, location, categories
  and buttons. Use letter spacing of about `0.03em`, since `0.11em` is too wide for long names.
- **One main button.** Everything else goes in a "…" menu: share, edit, invite, leave. Leaving asks for confirmation.
- **Sections without boxes.** Use headings and space, and a colored box only for something that needs attention.
- **Empty fields are hidden**, not shown as "Ikke angivet".

Main button on the group page:

| Visitor | Main button | Also visible |
|---|---|---|
| Logged out | Bliv medlem (opens signup, returns here) | Log ind |
| Logged in, not a member | Bliv medlem | Skriv til gruppen |
| Request sent | Anmodning sendt (disabled) | Skriv til gruppen |
| Invited | Acceptér | Afvis |
| Member | Skriv opslag | - |
| Admin or owner | Invitér | Pending requests, with a count |

Order on a phone, and of the main column on desktop: description, posts, members, location. On desktop, members and location
sit in a narrow right column. Show at most five members, with a link to the rest. Non-members see a friendly box in place of
the posts: "Opslag er kun for medlemmer".

On the profile page, the main button is "Skriv til {fornavn}", or "Redigér profil" on your own page. Then come description,
children, and the groups you are both members of. Never list other groups the person is in. If a logged-in visitor has
nothing in common with the person, hide that section.

## Steps

1. Add shared components: `PageHeader` (picture, name, details, buttons) and `InitialAvatar` (picture, or an initial on a brand
   color). Use `InitialAvatar` in the member list, search cards and posts as well.
2. Rebuild `GroupDetails.razor`. Move the choice of main button into one small method with unit tests, one per row in
   the table above.
3. Rebuild `PublicProfile.razor`, and add the query for shared groups. Remove `UserProfileCard` if nothing else uses it.
4. Give `GroupCard` and `UserCard` the same look through one shared card, and replace their inline styles. The search
   pages then match.
5. Write a proper description of groups for search engines: short description, town and member count.

Steps 1 and 2, step 3, and steps 4 and 5 are one PR each.

## Done when

- Every row in the main button table has a test, and `ProfilePrivacyTests` still passes.
- At 390 px wide, the group name, what it is, where it is and the main button are visible without scrolling.
- Everything works with keyboard only, and text contrast is at least 4.5:1.
- Long names, no picture, no description, no children and a one-member group have been checked.
- Each PR has before and after screenshots on phone and desktop.

## Out of scope

Cover photos, the edit pages, the member administration page, and [events](02-events.md). Leave room for events above the
posts.
