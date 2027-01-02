---
title: 'Task 13: Write to a group and ask to join'
status: 'In progress'
description: >-
  Tie "Skriv til gruppen" to the group instead of to its current administrators, and let people send a greeting with their
  request to join, which administrators can answer and approve in the chat.
purpose: 'Spec for conversations between a group and people outside it, and for requests to join.'
---

# Task 13: Write to a group and ask to join

## TL;DR

A chat does not know which group it is about, and a request to join carries no message. Group questions can end up in a private
chat, and administrators approve people they know nothing about. Give each person one conversation per group, shared with all its
administrators, and put the request there. Administrators also get a chat of their own, to talk about requests and the group.

Mockups: [phone, four screens](https://claude.ai/artifact/SMRnTo99K4p2NUmACtgPZV) (private to the owner until shared): "Bliv
medlem af en gruppe", "Skriv til en gruppe", "Anmodning til din egen gruppe" and "Administratorernes chat".

## Built so far / Next

- **Steps 1 and 2 are built**, step 2 in review. Next is step 3.
- Use `ChatService.StartGroupChatAsync` for the greeting in step 3. It starts the conversation, or adds to it if there is one,
  and refuses administrators and groups without any.
- `UpdateGroupChatsAsync` is the one place that decides who takes part. It also covers chats without a `GroupContactId`, so the
  administrators' chat in step 4 only has to be created. `ChatService` and `ChatDto.Group` only know chats with a contact so far.
- Former administrators keep their name on what they wrote, and lose their notifications about the conversation.
- When a person deletes their account, the administrators keep their answers, shown under "Tidligere bruger" (decided on
  2027-01-02). `GroupContactId` is therefore not a foreign key, or the chat would look like the administrators' chat.
- Old chats named after a group, and conversations whose group was deleted, are never opened as a private chat.
- A former administrator who is invited again comes back as an ordinary member. Accepting used to give their old rights back.
- Notifications about messages are unchanged: they show the sender's name, not the group's.
- `UpdateMembership` takes the status the administrator saw, and changes nothing if it has changed since. Without that, an
  outdated page could approve someone who had withdrawn. The "already answered" rule in step 3 is therefore in place: the chat
  only has to pass `PendingApprovalFromGroup` and show the error.
- `MembershipStatus` is a concurrency token, which also covers two administrators who answer at the same moment. It changes no
  columns, so it has no migration. The model snapshot picks it up with the migration in step 2.
- `WhereAdministrator` is the one definition of who runs a group. Use it for who takes part in step 2.
- A former administrator who asks to join again comes back as an ordinary member. Before, approval also gave their old rights back.
- The members page looks like the group page: requests first, then members, invited people, and people who were removed or
  rejected. There is no mockup for it. The search field is only shown with more than 10 people.
- Administrators who were removed come back as ordinary members when they are added again.
- The members page no longer shows people who have left or withdrawn. They appeared as "Ukendt status".
- The "⋮" menu is gone for pending requests, because changing the rights of someone who isn't a member always failed.

## Current state

**Writing to a group** (`ContactButton` in `GroupDetails.razor`, `OpenChat`)

- It starts an ordinary chat with everyone who is an administrator at that moment. `Chat` has no link to the group.
- `GetChatByUserIdsAsync` finds a chat by its exact set of people. If a group has one administrator, that is also their private
  chat with you: a question to the group opens the private chat, and a chat named after the group is reused for private messages.
  Two groups with the same only administrator share one chat.
- When administrators change, new ones cannot see earlier questions, and former ones keep getting messages. The next question
  starts a new chat.
- The chat is named "{gruppe} & {dit navn}" for both sides, shows one administrator's picture, and has no link to the group.
- People who are invited, and ordinary members, have no way to write to the administrators.
- An empty first message can be sent, since `SendMessageDialog` does not check it.

**Asking to join** (`RequestMembership`, `Members.razor`)

- "Bliv medlem" sends the request at once, without a message. It can be withdrawn with "Fortryd anmodning" while it is pending.
- Administrators see a name that links to the profile, with "Godkend" and "Afvis" next to it. The members page does not offer to
  write to the person.
- When one administrator answers, the notification is marked as read for the others.

## Design

Decided on 2026-12-29: administrators share one conversation per person, they get a chat of their own, and there is no chat for
all members.

- **One conversation per person and group.** The person sees the group's name and picture. Administrators see the person's name and
  picture, with the group's name below.
- **All current administrators and owners take part.** New ones see the whole conversation, and former ones lose access. The person
  is told this before writing.
- **"Bliv medlem"** opens a dialog with an optional greeting. The greeting becomes the first message. Without one, no conversation
  is created, and the request works as today.
- **In the conversation**, administrators see "{navn} vil gerne være med" with "Godkend" and "Afvis". The person sees "Anmodning
  sendt" and "Fortryd anmodning".
- **"Skriv til gruppen"** is shown to everyone logged in who is not an administrator. For members it is in the "…" menu.
- **The administrators' chat** is one per group, for the same administrators and owners. It is called "Administratorer", with
  the group's name below, and is only offered when there are at least two. Open it from the "…" menu on the group page, and with
  "Spørg de andre administratorer" in a pending request. New administrators can read everything, also what was said about
  themselves, so the header says "Nye administratorer kan læse alt".

## Steps

One PR each, in this order. Steps 2 and 3 need [task 12](12-chat.md).

### 1. Requests (built)

These work without any chat changes.

- Members page: link the name to the profile, and show "Godkend" and "Afvis" as buttons on pending requests.
- Mark the request's notification as read for all administrators when one of them answers.
- Add "Fortryd anmodning" to the group page. It only works while the request is pending, sets the status to `Left`, and removes
  the administrators' notification.

### 2. Conversations that belong to a group (built)

- Add nullable `GroupId` and `GroupContactId` (the person) to `Chat`, with a unique index on the pair, so two clicks cannot create
  two conversations. Filter the index on `GroupId` only: EF Core's default filter also skips rows without a `GroupContactId`,
  which is how step 4 marks the administrators' chat.
- `GetChatByUserIdsAsync` must skip chats with a `GroupId`. Group conversations are found by the pair instead.
- Update who takes part (`UserChat`) when someone becomes or stops being an administrator, leaves, or is removed. Do it in the same
  save as the change, in one place.
- Check on the server that the sender takes part in the chat. `SendMessageConsumer` does not check this today.
- When a group is deleted, keep the conversation, but without the link to the group. Save the group's name as `DisplayName`
  first.
- Existing chats stay as they are. They cannot be matched to a group with certainty, because only the name says so.
- Name, picture and link in the chat list and header come from the group or the person, not from `DisplayName`.

### 3. Greeting and answers in the chat

- Add the dialog to "Bliv medlem", and send the greeting to the group's conversation. If the greeting fails, the request still
  counts, and the person is told.
- Show the bar with the request in the conversation, for as long as it is pending. Both this and the members page use
  `UpdateMembership`, so the rules and notifications are the same.
- If another administrator has already answered, say so instead of changing it again.
- Send one notification for a request with a greeting, not two.

### 4. The administrators' chat

- Use a `Chat` with a `GroupId` and no `GroupContactId`. Who takes part follows the same rules as in step 2.
- Create it when the first message is sent, not when it is opened.
- Make it easy to tell apart from the conversation with the person, so nobody writes to the wrong one: another name, the group's
  picture, and "Kun administratorer kan læse med" above the message field.

## Done when

- A question to a group with one administrator never opens the private chat with that person, and the other way round.
- A new administrator can read and answer earlier questions, and a former one can neither open the chat nor receive messages.
- Tests cover both points above, the unique pair, withdrawing a request, and two administrators answering the same one.
- The person who asked to join can never open or receive messages from the administrators' chat, covered by a test.
- Only administrators can approve, checked on the server, also when the request is answered from the chat.
- An E2E test asks to join with a greeting, answers it as an administrator, and approves it in the chat.
- Checked with no greeting, a rejected person who asks again, an invited person, and a group whose only administrator leaves.

## Out of scope

A chat for all members of a group. Members have the group's posts for that.
