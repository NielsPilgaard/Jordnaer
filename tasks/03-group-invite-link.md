---
title: 'Task 03: Group invite link and QR code'
status: 'Built, in review'
description: >-
  A reusable link and QR code that group admins can post in an existing Facebook group or hang on a wall.
  People who use it join without waiting for approval.
purpose: 'Spec for reusable group invitations.'
---

# Task 03: Group invite link and QR code

## TL;DR

Today an admin invites one email address or user at a time (`InviteUserDialog.razor`). One reusable link lets an organiser
move an existing group in a single post.

## Design

- New `GroupInviteLink`: `GroupId`, `Token`, `CreatedByUserId`, `CreatedUtc`, `ExpiresAtUtc`, `RevokedUtc?`, `UseCount`.
  Keep it separate from `PendingGroupInvite`, which is tied to one email address.
- The token must be shown again later, so it is stored as is rather than hashed. Use at least 128 random bits,
  a default expiry of 90 days, and let admins revoke it.
- URL: `/invite/{token}`. Make sure it wins over the `/{userName}` route, and reserve `invite` as a username.

## Steps

1. Entity, migration, and create, revoke and accept methods in `MembershipService`.
2. Landing page with the group's name, description, member count and one button, "Bliv medlem". Mark it `noindex`.
3. Logged-out users go through signup with `returnUrl=/invite/{token}` and confirm with one click afterwards.
4. "Del invitation" in the group's admin menu: copy link, download QR code as PNG, revoke. Generate the QR code on the server,
   so the link is never sent to a third party.
5. Count joins with `GroupJoinsCounter`, tagged `source=link`.

## Choices made

- A group has one open link at a time. After it is revoked or expires, an admin can create a new one.
- An admin who removes or rejects someone sets `GroupMembership.RejectedByGroup`. It stays set when they ask to join again,
  so the link can't replace the approval. It is cleared when an admin lets them in or invites them.
- The migration sets it for everyone who is rejected today, and for open requests from people who were members or rejected
  before, because the old data can't tell the two apart. They need a normal approval.
- People who left by themselves, or have an open request or invitation, can use the link.
- Former admins who left come back as ordinary members.
- The token is 32 hex characters (128 bits), because the database ignores upper and lower case when it compares text.
- Joins that don't use a link are counted without a `source` tag, as before.

## Left

- Run the migration in production (`Migrations/migration_script.sql`).
- Scan a printed QR code with a phone.

## Done when

- A new user goes from link to active member without admin approval.
- Expired and revoked links show a friendly message and a link to the group's normal page.
- Someone who is already a member goes straight to the group.
- A user removed or rejected by an admin cannot get back in with the link.
