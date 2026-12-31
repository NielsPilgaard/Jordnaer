---
title: 'Task 12: Redesign the chat'
status: 'Built, in review'
description: >-
  Give the chat the look of the redesigned pages, show the last message in the chat list, and keep the message field and the
  other person's name visible while reading.
purpose: 'Spec for the redesign of the chat page, on phones and desktop.'
---

# Task 12: Redesign the chat

## TL;DR

The chat got the new colors in [task 07](07-color-palette.md) but kept its old layout. Rebuild the chat list, the messages and
the message field in the style of [task 11](11-search-groups-and-posts.md). How messages are sent and stored does not change.

Mockups: [clickable, desktop and phone](https://claude.ai/artifact/SMRnTo99K4p2NUmACtgPZV) (private to the owner until shared).
Group conversations in them are [task 13](13-group-messages-and-requests.md).

Do this before the [bottom bar](10-mobile-bottom-bar.md), because both change the height of the chat on phones.

## Current state

- **Chat list:** a row shows a picture, a name and "(3)" for unread messages. There is no last message or time, and no text
  for people without chats.
- **Unread count:** the number comes from notifications, and a chat gets only one until it is read. After a reload it therefore
  shows 1, however many messages are waiting.
- **Order:** a new message sorts the list by unread count only, so a chat from today can end up below an older one.
- **Messages:** each one is a `MudChip` with an `h6` heading and its own "sendt for 3 timer siden". Nothing separates the days.
- **Message field:** it is the last item in the scrolling list, so it disappears when you scroll up.
- **Scrolling:** `OnAfterRenderAsync` scrolls to the bottom on every render, so an incoming message interrupts reading older ones.
- **Header:** desktop has none. Phones show a name, without a picture or a link to the profile.
- **Markup:** `ChatPage.razor` has two nearly identical copies of the page, for phones and desktop.
- **CSS:** `chat.css` is loaded on every page and has rules for all lists and chips, such as `.mud-list-item .mud-typography`.

## Steps

One PR each, in this order. Each branch builds on the one before.

| Step | Branch | Status |
|---|---|---|
| 1. Chat list | `feat/12-chat-list` | Built, in review |
| 2. Conversation | `feat/12-chat-conversation` | Built, in review |
| 3. Message field and layout | `feat/12-chat-layout` | Built, in review |
| 4. Clean up | `feat/12-chat-cleanup` | Built, in review |

Choices made along the way:

- The list is sorted by the time of the last message, not `Chat.LastMessageSentUtc`, which is the time the chat was opened
  until someone writes a second message.
- A chat without messages says "Ingen beskeder endnu" and counts from when it was started.
- Messages you send from another device also show up in an open chat.
- The five minutes in a group of messages count from the first one, and the time shown is that of the last.
- All messages are in the page. `MudVirtualize` adds and removes them while you scroll, which screen readers would announce as
  new messages.
- "Sendt" now follows each message, so it's gone until the server has stored the new one.
- `chat.js` owns the message field, so typing and Enter don't wait for the server. It also does the scrolling, and fits the chat
  above the keyboard with `visualViewport`.
- On phones an open chat fills the whole screen, without the top bar. The cookie banner takes its own room instead of covering
  the message field.
- The browser's back button also leads from a chat to the list. After a link straight to a chat, the back button in the header
  goes to the list instead of the page before.
- Focus is in the message field on desktop. On phones it's on the name in the header, so the keyboard stays closed.
- The height is set at the top of `chat.css`, for `.mud-layout`. A bottom bar that is part of the layout gets room by itself.
- Without the leaked rules in `chat.css`, the menus in the member list and the switches in the notification settings are to the
  right, as their markup says. Notifications and search dropdowns look the same.

- When there's no room for more than the message field, like on a phone held sideways with the keyboard open, the header is
  hidden.
- Without a connection, the text stays in the field with a warning above it. The warning is hidden along with the header.

Checked with Maestro on an Android 16 emulator with Chrome 133: the keyboard doesn't cover the message field, upright or
sideways, and Enter on the keyboard sends. The same goes for Safari on simulated iPhones with iOS 18.6 and 26.2, using a saved
copy of the chat with its real script and styles.

### 1. Chat list

- Add the last message's text, sender and time to `ChatDto`, read in the same query as the chats in `GetChatsAsync`.
- A row shows picture, name, one line of the last message and the time. Start the line with "Dig: " for your own messages.
- Time is the clock time today, "I går" yesterday, and otherwise the date. Days and times are Danish time, not the
  server's. `PartnerDetailPage.razor` already looks up the time zone, so move that to a shared helper.
- Unread chats have a bold last message and a dot instead of a number. Screen readers hear "Ulæst".
- Sort by the newest message, and update text, time and order when a message is sent or received.
- Without chats, use `EmptyResult` with a short text and a link to `/users`.

### 2. Conversation

- **Header:** picture and name on both phones and desktop, linking to the profile. Phones also have the back button. In a chat
  with several people, show the names without a link, and the sender's name above their messages.
- **Bubbles:** plain elements instead of `MudChip`, with the rounded shape of `post-bubble`. Your own are to the right in
  `PlayLight`, others to the left in `Care`. Move shared bubble CSS to one place instead of copying it.
- **Grouping:** messages from the same person within five minutes sit close together, with one picture and one time. A line
  with "I dag", "I går" or the date separates the days.
- Message text is body text, not headings. Line breaks are kept and long links wrap.
- Keep the mark that shows your last message was sent.

### 3. Message field and layout

- Only the messages scroll. The header stays at the top and the message field at the bottom.
- The field starts at one line and grows to about five. Enter sends and Shift+Enter makes a new line, as today.
- The send button has the label "Send besked", and the field "Skriv en besked".
- Scroll to the bottom when a chat is opened, when you send, and when a message arrives while you are already at the bottom.
  Otherwise stay put and show a "Nye beskeder" button.
- Use one copy of the markup, and let CSS switch between one and two columns. Phones show either the list or the conversation.
- Desktop: white page, no `PageBand`, with the heading above the list. The chat is a tool, not a page for browsing.
- Set the height in one place, so task 10 can subtract the bottom bar.

### 4. Clean up

- Limit every rule in `chat.css` to the chat. Then check the pages that may have relied on them: notifications, group members
  and search dropdowns.
- Describe the chat in `docs/DESIGN_SYSTEM.md`, and update `docs/chat.md` where it no longer fits.

## Keep

- SignalR, MassTransit, the message cache and the chat counters.
- `/chat/{id}` links, and the back button on phones leading to the list.
- Text typed before the page is ready, and the search box "Start samtale med...".
- The footer and the Kupro feedback button stay hidden, the latter only in an open chat. Its CSS rule depends on
  `.chat-input-field`.

## Done when

- At 320x568, 390x844 and 1280x800 the header and message field are visible while scrolling through a long chat.
- On a real iPhone and Android phone, the open keyboard does not cover the message field.
- A message that arrives while you read older ones does not move the page.
- The list shows the newest chat first, after sending, receiving and reloading.
- Everything works with keyboard only, text contrast is at least 4.5:1, and new messages are announced to screen readers.
- No chats, a new chat without messages, no picture, long names, long messages and chats with several people have been checked.
- Tests cover the last message in `GetChatsAsync` and the grouping by person and day.
- `ChatTests` pass. `GetMessage` and `SendButton` in the E2E page object need new selectors, since they rely on headings and on
  the button's place inside the field.
- Each PR has before and after screenshots on phone and desktop.

## Out of scope

Pictures and files, reactions, read receipts, "skriver...", editing or deleting messages, starting group chats, loading long chats
in parts, and everything in [task 13](13-group-messages-and-requests.md).
