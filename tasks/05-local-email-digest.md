---
title: 'Task 05: Local email digest'
status: 'Planned'
description: >-
  A weekly "Nyt nær dig" email with new groups, posts, families and upcoming events near the member.
  Nothing is sent when there is nothing new.
purpose: 'Spec for the weekly digest email.'
---

# Task 05: Local email digest

## TL;DR

Members have little reason to come back on their own. A short weekly email shows what is happening nearby. It extends
the matching and settings from [task 04](04-nearby-alerts.md).

## Design

- Replace the on/off choice from task 04 with a frequency: `Aldrig`, `Dagligt`, `Ugentligt`. Never send both a daily alert
  and a weekly digest to the same person.
- Existing members must not be signed up automatically. Ask them in the app. New members choose during `CompleteProfile`,
  with nothing preselected.

## Steps

1. Add the frequency and a migration that keeps the choices people have already made.
2. Build the content: upcoming events first (when task 02 is live), then groups, posts and number of new families.
   At most five items per section.
3. Create the email with `EmailContentBuilder`. Do not send it through the `SendEmail` consumer as it is today: it retries
   on every exception, also after Azure may have accepted the email. Give the digest a send path that only retries when
   Azure has clearly rejected the email. Leave the row from step 4 as `Claimed` when the outcome is unknown.
4. Send Thursday morning Danish time, so people can plan the weekend. Save one row per user and week, with a
   unique key and a status (`Claimed`, `Sent`), before sending. After a restart, send only to people without a row. Do not
   resend `Claimed` rows: a lost digest is better than two copies. Log how many there are.
5. Add UTM parameters to the links and a `jordnaer_email_digests_sent_total` counter.

## Done when

- No email goes out when there is nothing new.
- Every email has a working one-click unsubscribe link and `List-Unsubscribe` header.
- Restarting the app during sending, or an error after Azure accepts the email, does not send anyone two copies.
- The email is previewable in `/backoffice/emails`.
