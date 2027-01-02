---
title: 'Adoption tasks: execution order'
status: 'In progress'
description: >-
  Order and scope of the tasks that should get more parents to sign up for, and return to, Mini Møder.
purpose: 'Index of the adoption tasks and the rules they share.'
---

# Adoption tasks

## TL;DR

Visitors find little activity and no reason to come back. Do the open tasks from the top of the table.
Events (02) are deferred.

| # | Task | Why | Depends on | Status |
|---|---|---|---|---|
| 07 | [New color palette](07-color-palette.md) | The site looks dull and buttons are hard to read | - | Done |
| 08 | [Group and profile pages](08-group-and-profile-pages.md) | Where parents decide to join or write | 07 | Done |
| 09 | [Static pages in Astro](09-astro-static-pages.md) | Makes the first visit on a phone faster | 01 for the landing page design | Built, measure after deploy |
| 01 | [Landing page and navigation](01-landing-page-and-navigation.md) | Show nearby groups right away | 09, steps 1-2 | Done |
| 11 | [Søg, Grupper and Opslag](11-search-groups-and-posts.md) | The pages look dull and hide their results | 07, 08 | Merged |
| 03 | [Group invite link and QR code](03-group-invite-link.md) | Lets organisers bring their own members | - | Merged, see what's left in the task |
| 12 | [Chat](12-chat.md) | It only got the new colors, and hides the message field when you scroll | 07, 11 | Done |
| 13 | [Write to a group and ask to join](13-group-messages-and-requests.md) | Questions can land in a private chat, and requests carry no message | 12 | Step 2 of 4 in review |
| 10 | [Bottom bar on phones](10-mobile-bottom-bar.md) | The main pages are hidden behind a menu on phones | 01, 09, 12 | Planned |
| 04 | [Nearby alerts](04-nearby-alerts.md) | Turns an empty search into a signup | - | Planned |
| 05 | [Local email digest](05-local-email-digest.md) | Brings members back | 04 | Planned |
| 06 | [Local pages](06-local-pages.md) | Search traffic for "legegruppe + by" | - | Planned |
| 02 | [Events](02-events.md) | A concrete reason to join and return | - | Deferred: large and error-prone |

Build 04, 05 and 06 without events. Event alerts, digests and pages can be added if 02 is picked up again.

## Scope rules

- No guides, blog posts, or other editorial content.
- We do not create groups, events or posts ourselves. Pages only show what users and partners have added.
- Never show a user's or group's exact address to non-members, or in emails and public pages.
- User-facing text is in Danish. Follow the tone in [media/AGENTS.md](../media/AGENTS.md).

## Measuring

Funnel counters live in `JordnaerMetrics.cs`: `jordnaer_visits_total` → `jordnaer_auth_registrations_total` →
`jordnaer_auth_first_login_total` → `jordnaer_profile_completed_total` → `jordnaer_group_membership_requests_total` →
`jordnaer_group_joins_total` → `jordnaer_chat_chat_started_sent_total`.

Note a 30-day baseline before shipping 01. New features add their own counter and include it in `InitializeFunnelCounters()`.
