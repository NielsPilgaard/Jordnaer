---
title: 'Adoption tasks: execution order'
status: 'Planned'
description: >-
  Order and scope of the tasks that should get more parents to sign up for, and return to, Mini Møder.
purpose: 'Index of the adoption tasks and the rules they share.'
---

# Adoption tasks

## TL;DR

Visitors find little activity and no reason to come back. Do the tasks in order, except 07 and 08:
do those first, because 01 and 06 reuse their colors and cards.
Then do steps 1-2 of 09, because the landing page in 01 is built in Astro.

| # | Task | Why | Depends on |
|---|---|---|---|
| 01 | [Landing page and navigation](01-landing-page-and-navigation.md) | Show nearby groups right away | 09, steps 1-2 |
| 02 | [Events](02-events.md) | A concrete reason to join and return | - |
| 03 | [Group invite link and QR code](03-group-invite-link.md) | Lets organisers bring their own members | - |
| 04 | [Nearby alerts](04-nearby-alerts.md) | Turns an empty search into a signup | - |
| 05 | [Local email digest](05-local-email-digest.md) | Brings members back | 04 (02 adds events) |
| 06 | [Local pages](06-local-pages.md) | Search traffic for "legegruppe + by" | Better after 02 |
| 07 | [New color palette](07-color-palette.md) | The site looks dull and buttons are hard to read | - |
| 08 | [Group and profile pages](08-group-and-profile-pages.md) | Where parents decide to join or write | 07 |
| 09 | [Static pages in Astro](09-astro-static-pages.md) | Pages take 7-8 seconds to load on a phone | 01 for the landing page design |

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
