---
title: 'Task 02: Events (Begivenheder)'
status: 'Deferred'
description: >-
  First version of events: create, list, view, RSVP and share local meetups, including weekly ones.
  Invitations, payments and live updates are left out.
purpose: 'Spec for the first version of the events feature.'
---

# Task 02: Events (Begivenheder)

## TL;DR

Let groups and parents publish meetups with a date and place, and let others answer "Vi kommer". The only public post on
the site today is really a weekly meetup in Risskov, so the need is there. `/events` is currently just a heading.

A larger spec was deleted earlier. Read it with
`git log --diff-filter=D --oneline -- tasks/07-events.md`, then `git show <commit>^:tasks/07-events.md`.
This task replaces it with a smaller scope.

## Scope

**In:** title, description, start and end, place, age range, optional price text, optional group, weekly or biweekly
repetition, RSVP, cancellation, public share link, reminder email.

**Out:** email invitations, "maybe"/"interested", cover images, payments, SignalR updates, comments.

## Data

- `Event`: the fields above, `CreatedByUserId`, `GroupId?`, `Visibility` (`Public`, `GroupMembers`), `RepeatsEveryWeeks?`,
  `RepeatsUntil?`, `CancelledUtc?`. Location columns follow `Group`, including `ZipCodeLocation`.
- `EventAttendance`: `EventId`, `UserProfileId`, `OccurrenceDate`, `CreatedUtc`. A row means "Vi kommer".
- Calculate occurrences from the repetition fields in a pure function. Do not store a row per occurrence.
- Store times as UTC, but repeat in Danish local time, so a 12:00 meetup stays at 12:00 across daylight saving changes.

## Steps

1. Entities, `DbContext` configuration and migration (`/add-migration`).
2. Occurrence calculation with unit tests: weekly, biweekly, end date, daylight saving.
3. `Features/Events/EventService.cs` with `IDbContextFactory` and `OneOf` results. Owners edit their own events; group admins
   edit their group's events. Enforce permissions in the service, not only in the UI.
4. Pages: `/events` (upcoming, filter by postcode), `/events/{id}`, `/events/create`, `/events/{id}/edit`.
   Public events are readable without login. Show the exact address only to people who have answered "Vi kommer".
5. Show upcoming events on the group page, with a "Opret begivenhed" button for admins.
6. Logged-out "Vi kommer" goes to signup with `returnUrl`, like "Bliv medlem" in `GroupDetails.razor`.
7. Add public events to `SitemapEndpoint.cs`, and schema.org `Event` JSON-LD to the event page.
8. Daily background service that emails attendees the day before. Follow `NotificationCleanupService` and add a notification setting.
9. Put it behind the existing `Events` feature flag, then add it to the navigation.

## Done when

- The Risskov meetup can be entered as one repeating event and shows its next date.
- A logged-out visitor can open a shared event link, sign up and land back on the event.
- Cancelling emails everyone attending and shows "Aflyst" on the page.
- A non-attendee never receives the exact address, including in the page's HTML.
- Deleting a user also removes their attendances and handles the events they own (see `docs/delete_user.md`).
