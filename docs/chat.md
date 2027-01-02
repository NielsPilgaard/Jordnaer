# Chat

## The page

| Part | File |
|---|---|
| Loads the chats, listens to SignalR, and opens and closes chats | `Pages/Chat/ChatPage.razor` |
| The list, sorted by the newest message | `Features/Chat/ChatSelector.razor` |
| The open chat: header, messages and message field | `Features/Chat/ChatConversation.razor` |
| The messages, grouped by day and person | `Features/Chat/ChatMessages.razor`, `ChatMessageRun.cs` |
| Scrolling, sending with Enter, and fitting the chat above a phone's keyboard | `wwwroot/js/chat.js` |

- The address decides which chat is open. If it was opened from the list, the browser's back button leads back to `/chat`.
  After a link straight to a chat, it leads to the page before, but the back button in the header still goes to the list.
- `chat.js` owns the message field and calls `SendAsync`. If the connection is down, the text stays in the field
  and a warning is shown, next to the field if there's no room above it. Blazor never answers a call made without a
  connection, so `chat.js` asks `window.blazorConnection` from `boot.js`.
- An iPhone reports Shift when its keyboard is about to write a capital letter, so only a Shift key that is held down makes
  Enter a new line.
- A message is shown right away. If the last message in the chat is your own, it says "Sendt" when the server has stored it
  and sent it back through SignalR.
- `role="log"` makes screen readers announce new messages. Load the messages before the chat is shown, or all of them are read.
- The number of unread messages is never shown, because a chat gets only one notification until it's read.
- See [the design system](DESIGN_SYSTEM.md#chat) for the look.

## Conversations with a group

- Each person has one conversation per group, found by `Chat.GroupId` and `Chat.GroupContactId` (the person). A unique index
  makes sure of it. If two first messages are sent at the same time, `StartChatConsumer` adds the second to the first's chat.
- The person and all current administrators take part. Call `LockGroupChatsAsync` and then `UpdateGroupChatsAsync`
  before saving any change to who administrates a group. The lock makes changes and new conversations in the same group wait for
  each other, so nobody is added after they stopped being an administrator. `UpdateGroupChatsAsync` gives new administrators the whole conversation, and removes former ones along with their
  notifications about it.
- The name, picture and link come from the group or the person (`ChatDtoExtensions`), never from `DisplayName`.
- `DisplayName` is only set on chats about a group: those from before chats had a `GroupId`, and those whose group was deleted.
  `GetChatByUserIdsAsync` skips both, so they are never opened as a private chat.
- `GroupContactId` is not a foreign key. When the person deletes their account, it stays, so the administrators keep their
  answers, shown under "Tidligere bruger".

## Start Chat Flow:

Finding someone with the search on the /chat page opens the chat right away, also when it's a new one. Otherwise:

1. User clicks send message button on other user's profile or group's page
1. A dialog asks for the first message. If they already have a chat, it's opened on the /chat page instead
1. User sends message to backend
1. System sends message to topic
1. System picks up the message from the queue
1. System saves message
1. System sends message to recipient through SignalRHub
1. Recipient can now see the message if they have the chat open, otherwise they get a notification

---

### Flowchart

```mermaid

flowchart
  UserClick[User clicks send message button on other user's profile or group's page] --> Redirect[A dialog, or an existing chat on /chat, opens]
  Redirect --> MessageBackend[User sends message to backend]
  MessageBackend --> QueueMessage[Backend sends message to queue]
  QueueMessage --> PickMessage[System picks up the message from the queue]
  PickMessage --> SaveMessage[System saves message]
  SaveMessage --> SignalRHub[System sends message to recipient through SignalRHub]
  SignalRHub -- Recipients have the chat open --> MessageVisible[Message becomes visible in chat]
  SignalRHub -- Recipients do not have the chat open --> Notification[Notification is sent to recipients]

```

### Sequence Diagram

```mermaid
sequenceDiagram
  participant U as User
  participant B as Backend
  participant Q as Queue
  participant F as System
  participant S as SignalRHub
  participant R as Recipients

  U->>B: Send message
  B->>Q: Add message to queue
  Q->>F: System picks message
  F->>F: Saves message
  F->>S: Sends message through SignalRHub
  Note over F,S: If recipients have the chat open
  S->>R: Message becomes visible in chat
  Note over F,S: If recipients do not have the chat open
  S->>R: Notification is sent to recipients
```
