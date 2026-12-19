---
title: 'Task 06: Local pages'
status: 'Planned'
description: >-
  Automatic public pages per town that list the groups and events users have added there. No written
  content, and no page for towns without activity.
purpose: 'Spec for data-driven local landing pages.'
---

# Task 06: Local pages

## TL;DR

Parents search for "legegruppe Aarhus". Give each town with real activity a page that lists it. The pages are built entirely
from existing data, so they need no editorial work.

## Design

- URL: `/lokalt/{by}`, for example `/lokalt/aarhus`. Make sure it wins over the `/{userName}` route.
- A town gets a page when it has at least two groups or upcoming public events. Below that, return 404 and leave it out of the sitemap.
- Combine postal districts into towns ("Aarhus C" and "Aarhus N" become Aarhus) in a pure, unit-tested function.
- HJEM's local branches can be listed with a link to HJEM, but do not count towards the threshold.

## Steps

1. Town grouping and slugs (`æ` → `ae`, `ø` → `oe`, `å` → `aa`) with unit tests.
2. Service that returns a town's groups and events. Cache it with FusionCache and the existing `group` tag.
3. Page with the heading "Legegrupper og fællesskaber i {by}", the list, a map and a signup button. Reuse `GroupCard`.
4. Unique title and description from the data, such as "4 grupper for børnefamilier i Aarhus".
5. Add the pages to `SitemapEndpoint.cs`, and link to them from `/groups/discover` and group pages.

## Done when

- Towns at the threshold have a page in the sitemap; towns below it return 404.
- The list is in the prerendered HTML.
- A page disappears by itself when its activity does.
