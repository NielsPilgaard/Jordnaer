---
title: 'Task 10: Bottom bar on phones'
status: 'Planned'
description: >-
  Replace the hamburger menu on phones with a fixed bottom bar, so the main pages are always visible and
  one tap away.
purpose: 'Spec for the mobile navigation, in Blazor and on the static Astro pages.'
---

# Task 10: Bottom bar on phones

## TL;DR

On a phone, the main pages are hidden behind a hamburger menu in the top corner, the hardest place to reach with a thumb.
Move those links to a bar at the bottom of the screen, as in an app, and remove the hamburger menu.

## Current state

- Below 768px, `Pages/Shared/TopBar.razor` shows a hamburger menu with Hjem, Søg, Grupper, Opslag and Chat.
- The unread chat count is inside that menu, so you only see it after opening the menu.
- The menu's label is in English ("Toggle navigation menu"), and the current page is only marked with a colour.
- The bell, profile menu and "Opret konto" are in the top bar on phones too. They stay there.
- `site.webmanifest` has `display: standalone`, so the site can already be opened from the home screen without a browser bar.

## Links

| Visitor | Links, left to right |
|---|---|
| Logged in | Hjem `/`, Søg `/users`, Grupper `/groups`, Opslag `/posts`, Chat `/chat` |
| Logged out | Hjem, Grupper, Opslag, Log ind `/Account/Login` |
| Static pages, which can't tell | Hjem, Grupper, Opslag |

- Never more than five links. Each has an icon and a visible label.
- Opslag follows the `Posts` feature flag in Blazor. The other links share the space when it is off.
- Søg is left out when logged out, because `/users` requires a login.

## Steps

Start after #534 and #540 are merged. They add the static pages and the new cookie notice, which both share the bottom of the
screen with the bar.

1. Add `BottomBar.razor` and render it from `TopBar.razor`, outside `MudAppBar`. Pass it the current path and unread chat
   count, so there is no extra SignalR subscription or database query.
2. Show it below 768px with a media query, like `.topbar-mobile`. Do not use `MudHidden` or JavaScript: the bar must be in the
   prerendered HTML, and work on `/Account/*`, which is not interactive.
3. Remove the hamburger menu and its CSS. Desktop navigation is unchanged.
4. Add `viewport-fit=cover` to the viewport tag and `env(safe-area-inset-bottom)` to the bar's padding, so the iPhone home
   indicator does not cover the links. Check the sides in landscape too.
5. Keep the bar's height in one CSS variable, and use it to make room for the bar (see below).
6. Add the same bar to `site/`, with the links from `Header.astro`. On phones the header then only shows "Opret konto" on the
   landing page.
7. Describe the bar in `docs/DESIGN_SYSTEM.md`.

## Accessibility

- `<nav aria-label="Hovedmenu">` with a list of plain links. No `role="tablist"`: these are pages, not tabs.
- `aria-current="page"` on the current page, marked with more than colour, for example a filled background behind the icon.
- Each link is at least 48px high and fills its share of the width.
- Text and icons have at least 4.5:1 contrast, using the pairs in `docs/DESIGN_SYSTEM.md`.
- Visible focus outline. Icons are `aria-hidden`.
- The count is unread chats, not messages: several unread messages in one chat count as one. Screen readers hear it in words,
  for example "Chat, 3 ulæste samtaler". Show "99+" above 99.
- Labels use `rem` and stay readable at 200% text size and 320px width.
- Focused fields and links are not hidden behind the bar (`scroll-padding-bottom`).

## Things that share the bottom of the screen

- **Page content and footer:** add padding below the footer, so its last links can be reached.
- **Chat:** hide the bar while a conversation is open, so it does not cover the message field or keyboard. The back button
  leads to the chat list, where the bar is shown. `ChatPage.razor` uses `90svh` on phones and overrides the padding on
  `#main-content`, so its height must leave room for the bar. It uses the phone layout up to 960px, but the bar stops at 768px.
- **Cookie notice:** sits directly above the bar and covers none of its links.
- **Snackbars:** `BottomCenter` is the default, so move them above the bar on phones.
- **Dialogs, menus and `#blazor-error-ui`:** shown on top of the bar.
- **Kupro feedback button (#536), if merged:** must not cover a link.

## Not included

- Service worker, offline support, push notifications or an install prompt.
- Hiding the bar on scroll, page transitions or swipe gestures.
- A new top bar or changes to the profile menu.

## Done when

- On a phone, every link in the table is visible and opens its page with one tap, and the hamburger menu is gone.
- At 320x568, 390x844 and 844x390 nothing in the bar is cut off, and it covers no button, field or footer link.
- From 768px wide the bar is hidden, and the desktop navigation looks as before.
- The unread chat count in the bar goes up when a message arrives in a chat with nothing unread, stays the same for further
  messages in that chat, and goes down when the chat is read.
- Links between static pages and Blazor pages work in both directions.
- E2E tests at 390x844 cover the links logged in and logged out, `aria-current`, the unread count, and sending a chat message.
- Checked on a real iPhone and Android phone, in the browser and opened from the home screen, and with VoiceOver or TalkBack.
- Lighthouse accessibility on mobile is no lower than before on `/` and `/groups/discover`.
