---
title: 'Task 04: Nearby alerts'
status: 'Planned'
description: >-
  Members can ask to be told when a new family, group or event appears near them, so an empty search
  still leads to something.
purpose: 'Spec for location-based alerts.'
---

# Task 04: Nearby alerts

## TL;DR

With few users, most searches come back empty and people leave. Offer "Giv mig besked, når der sker noget nær mig" instead.

## Design

- `NearbyAlert`: `UserProfileId` (unique), `RadiusKm` (default 20), `IncludeFamilies`, `IncludeGroups`, `IncludeEvents`,
  `LastSentUtc`. Use the location already on the user's profile.
- Requires an account. Email alerts for anonymous visitors would need separate consent handling, so leave them out.
- Off by default. The user turns it on.

## Steps

1. Entity, migration and service with `IDbContextFactory`.
2. Show the offer when a user or group search is empty, and once on the dashboard. Logged-out users go to signup with `returnUrl`.
3. Daily background service that finds new content inside the radius since `LastSentUtc`, and sends at most one combined
   in-app notification and email a day through `INotificationService`.
4. Add it to `/settings/notifications`, and put a one-click unsubscribe link in the email.

## Privacy

- Say "En ny familie i 8240 Risskov". Never include children's details, an exact address or the distance.
- Only include families whose profile is complete and who can already be found in user search.

## Done when

- A user with alerts on gets one message about a new group in range, and none about groups outside it or created by themselves.
- Running the job twice on the same day sends nothing new.
- Unsubscribing works without logging in.
