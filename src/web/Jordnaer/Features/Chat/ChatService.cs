using Jordnaer.Database;
using Jordnaer.Features.Membership;
using Jordnaer.Features.Notifications;
using Jordnaer.Shared;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using OneOf;
using OneOf.Types;

namespace Jordnaer.Features.Chat;

public interface IChatService
{
	Task<List<ChatDto>> GetChatsAsync(string userId, CancellationToken cancellationToken = default);

	Task<OneOf<Success, Error<string>>> MarkMessagesAsReadAsync(string userId, Guid chatId, CancellationToken cancellationToken = default);

	Task<OneOf<List<ChatMessageDto>, Error<string>>> GetChatMessagesAsync(string userId, Guid chatId, int skip, int take, CancellationToken cancellationToken = default);

	ValueTask<OneOf<Guid, Error<string>>> StartChatAsync(StartChat chat,
		CancellationToken cancellationToken = default);

	/// <summary>
	/// Starts the conversation between the sender and a group, or adds to it if they already have one.
	/// </summary>
	Task<OneOf<Success, Error<string>>> StartGroupChatAsync(Guid groupId, string senderId, string text,
		CancellationToken cancellationToken = default);

	ValueTask<OneOf<Success, Error<string>>> SendMessageAsync(ChatMessageDto chatMessage,
		CancellationToken cancellationToken = default);

	Task SetChatNameAsync(SetChatName setChatName,
		CancellationToken cancellationToken = default);

	/// <summary>
	/// Finds a private chat. Conversations with groups are found with <see cref="GetGroupChatAsync"/>.
	/// </summary>
	Task<OneOf<Guid, NotFound>> GetChatByUserIdsAsync(string userId, ICollection<string> userIds,
		CancellationToken cancellationToken = default);

	Task<OneOf<Guid, NotFound>> GetGroupChatAsync(Guid groupId, string contactId,
		CancellationToken cancellationToken = default);
}

public class ChatService(
	IDbContextFactory<JordnaerDbContext> contextFactory,
	IPublishEndpoint publishEndpoint,
	INotificationService notificationService,
	ILogger<ChatService> logger)
	: IChatService
{
	public async Task<List<ChatDto>> GetChatsAsync(string userId, CancellationToken cancellationToken = default)
	{
		await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
		var chats = await context
						  .Chats
						  .AsNoTracking()
						  .Where(chat => chat.Recipients.Any(recipient => recipient.Id == userId))
						  .Select(chat => new ChatDto
						  {
							  DisplayName = chat.DisplayName,
							  Id = chat.Id,
							  LastMessageSentUtc = chat.LastMessageSentUtc,
							  StartedUtc = chat.StartedUtc,
							  Recipients = chat.Recipients.Select(recipient => recipient.ToUserSlim()).ToList(),
							  Group = chat.GroupContactId == null ? null : new ChatGroupDto
							  {
								  Id = chat.GroupId,
								  Name = chat.Group != null ? chat.Group.Name : chat.DisplayName!,
								  ProfilePictureUrl = chat.Group != null ? chat.Group.ProfilePictureUrl : null,
								  ContactId = chat.GroupContactId
							  },
							  LastMessage = chat.Messages
												.OrderByDescending(message => message.SentUtc)
												.Select(message => message.ToChatMessageDto())
												.FirstOrDefault(),
							  UnreadMessageCount = context.Notifications.AsNoTracking().Count(n =>
								  n.RecipientId == userId &&
								  n.SourceType == NotificationSourceType.Chat &&
								  n.SourceId == chat.Id.ToString() &&
								  !n.IsRead)
						  })
						  .ToListAsync(cancellationToken);

		await AddFormerRecipientsAsync(context, [.. chats.Where(chat => chat.Group is not null)], cancellationToken);

		return [.. chats.OrderByDescending(chat => chat.LastActivityUtc)];
	}

	/// <summary>
	/// Former administrators no longer take part, but what they wrote should still have their name.
	/// </summary>
	private static async Task AddFormerRecipientsAsync(JordnaerDbContext context, List<ChatDto> groupChats, CancellationToken cancellationToken)
	{
		if (groupChats.Count is 0)
		{
			return;
		}

		var chatIds = groupChats.Select(chat => chat.Id).ToList();
		var formerRecipients = await context.ChatMessages
											.AsNoTracking()
											.Where(message => chatIds.Contains(message.ChatId) &&
															  !context.UserChats.Any(userChat => userChat.ChatId == message.ChatId &&
																								 userChat.UserProfileId == message.SenderId))
											.Select(message => new { message.ChatId, message.SenderId })
											.Distinct()
											.ToListAsync(cancellationToken);
		if (formerRecipients.Count is 0)
		{
			return;
		}

		var userIds = formerRecipients.Select(x => x.SenderId).Distinct().ToList();
		var users = await context.UserProfiles
								 .AsNoTracking()
								 .Where(user => userIds.Contains(user.Id))
								 .ToDictionaryAsync(user => user.Id, user => user.ToUserSlim(), cancellationToken);

		foreach (var chat in groupChats)
		{
			chat.FormerRecipients.AddRange(formerRecipients
				.Where(x => x.ChatId == chat.Id && users.ContainsKey(x.SenderId))
				.Select(x => users[x.SenderId]));
		}
	}

	public async Task<OneOf<Success, Error<string>>> MarkMessagesAsReadAsync(string userId, Guid chatId, CancellationToken cancellationToken = default)
	{
		try
		{
			await notificationService.MarkSourceAsReadAsync(userId, NotificationSourceType.Chat, chatId.ToString(), cancellationToken);
			return new Success();
		}
		catch (Exception ex)
		{
			logger.LogError(ex, "Failed to mark messages as read for UserId {UserId} in ChatId {ChatId}.", userId, chatId);
			return new Error<string>(ex.Message);
		}
	}

	private const string NotFound = "Chat does not exist, unable to get messages for it.";

	public async Task<OneOf<List<ChatMessageDto>, Error<string>>> GetChatMessagesAsync(string userId, Guid chatId, int skip, int take, CancellationToken cancellationToken = default)
	{
		await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

		var chat = await context.Chats
								.AsNoTracking()
								.AsSingleQuery()
								.Include(chat => chat.Recipients)
								.FirstOrDefaultAsync(x => x.Id == chatId, cancellationToken);
		if (chat is null)
		{
			logger.LogDebug(NotFound);
			return new Error<string>(NotFound);
		}

		// Check if any of the recipients are the user we're fetching messages for
		if (chat.Recipients.All(x => x.Id != userId))
		{
			logger.LogWarning(
				"Tried to get chat messages for chat {ChatId} and UserId {UserId}, but that user is not part of that chat. Access denied.", chatId, userId);

			return new Error<string>(
				$"Tried to get chat messages for chat {chatId} and UserId {userId}, but that user is not part of that chat. Access denied.");
		}

		var chatMessages = await context
								 .ChatMessages
								 .AsNoTracking()
								 .Where(message => message.ChatId == chatId)
								 .OrderBy(message => message.SentUtc)
								 .Skip(skip)
								 .Take(take)
								 .Select(message => message.ToChatMessageDto())
								 .ToListAsync(cancellationToken);
		return chatMessages;
	}

	public async ValueTask<OneOf<Guid, Error<string>>> StartChatAsync(StartChat chat, CancellationToken cancellationToken = default)
	{
		await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
		var chatAlreadyExists = await context
									  .Chats
									  .AsNoTracking()
									  .AnyAsync(existingChat => existingChat.Id == chat.Id, cancellationToken);

		if (chatAlreadyExists)
		{
			logger.LogWarning("Failed to create chat with id {ChatId}, it has already been created.", chat.Id);

			return new Error<string>("Failed to create chat, it has already been created.");
		}

		await publishEndpoint.Publish(chat, cancellationToken);

		return chat.Id;
	}

	public async Task<OneOf<Success, Error<string>>> StartGroupChatAsync(Guid groupId, string senderId, string text, CancellationToken cancellationToken = default)
	{
		await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

		var group = await context.Groups
								 .AsNoTracking()
								 .Where(x => x.Id == groupId)
								 .Select(x => new { x.Name, x.ProfilePictureUrl })
								 .FirstOrDefaultAsync(cancellationToken);
		if (group is null)
		{
			return new Error<string>("Gruppen findes ikke længere.");
		}

		var administratorIds = await context.GroupMemberships
											.AsNoTracking()
											.WhereAdministrator()
											.Where(x => x.GroupId == groupId)
											.Select(x => x.UserProfileId)
											.ToListAsync(cancellationToken);
		if (administratorIds.Count is 0)
		{
			return new Error<string>("Gruppen har ingen administratorer, der kan læse din besked.");
		}

		if (administratorIds.Contains(senderId))
		{
			return new Error<string>("Du er selv administrator i gruppen.");
		}

		var chatId = NewId.NextGuid();
		var now = DateTime.UtcNow;
		await publishEndpoint.Publish(new StartChat
		{
			Id = chatId,
			InitiatorId = senderId,
			LastMessageSentUtc = now,
			StartedUtc = now,
			Group = new ChatGroupDto
			{
				Id = groupId,
				Name = group.Name,
				ProfilePictureUrl = group.ProfilePictureUrl,
				ContactId = senderId
			},
			Messages =
			[
				new ChatMessageDto
				{
					Id = NewId.NextGuid(),
					ChatId = chatId,
					SenderId = senderId,
					Text = text,
					SentUtc = now
				}
			]
		}, cancellationToken);

		return new Success();
	}

	public async ValueTask<OneOf<Success, Error<string>>> SendMessageAsync(ChatMessageDto chatMessage, CancellationToken cancellationToken = default)
	{
		await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
		var messageAlreadyExists = await context
										 .ChatMessages
										 .AsNoTracking()
										 .AnyAsync(message => message.Id == chatMessage.Id, cancellationToken);
		if (messageAlreadyExists)
		{
			logger.LogError("Message already exists.");
			return new Error<string>("Message already exists.");
		}

		// SendMessageConsumer checks it too, but only this check can tell the sender. A chat that was just started may not be saved yet.
		var senderIsNotInChat = await context
									  .Chats
									  .AsNoTracking()
									  .AnyAsync(chat => chat.Id == chatMessage.ChatId &&
														chat.Recipients.All(recipient => recipient.Id != chatMessage.SenderId), cancellationToken);
		if (senderIsNotInChat)
		{
			logger.LogWarning("User {UserId} tried to write in chat {ChatId} without taking part in it.", chatMessage.SenderId, chatMessage.ChatId);
			return new Error<string>("The sender does not take part in the chat.");
		}

		await publishEndpoint.Publish(chatMessage.ToSendMessage(), cancellationToken);

		return new Success();
	}

	public async Task SetChatNameAsync(SetChatName setChatName, CancellationToken cancellationToken = default)
	{
		await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
		var chat = await context.Chats.FindAsync([setChatName.ChatId], cancellationToken);
		if (chat is null)
		{
		}

		// TODO Set the chat name here, e.g., chat.Name = setChatName.NewName;
		// Then update the database context and save changes.

		await publishEndpoint.Publish(setChatName, cancellationToken);
	}

	public async Task<OneOf<Guid, NotFound>> GetChatByUserIdsAsync(string currentUserId, ICollection<string> userIds, CancellationToken cancellationToken = default)
	{
		await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
		var existingChat = await context
								 .Chats
								 .AsNoTracking()
								 // Only chats about a group have a name: those from before chats had a group, and those whose group was deleted
								 .Where(chat => chat.GroupId == null && chat.DisplayName == null)
								 .Where(chat => chat.Recipients.Any(recipient => recipient.Id == currentUserId))
								 .FirstOrDefaultAsync(chat => chat.Recipients.Count == userIds.Count &&
															  chat.Recipients.All(recipient => userIds.Contains(recipient.Id)), cancellationToken);

		return existingChat is null
				   ? new NotFound()
				   : existingChat.Id;
	}

	public async Task<OneOf<Guid, NotFound>> GetGroupChatAsync(Guid groupId, string contactId, CancellationToken cancellationToken = default)
	{
		await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
		var chatId = await context
						   .Chats
						   .AsNoTracking()
						   .Where(chat => chat.GroupId == groupId && chat.GroupContactId == contactId)
						   .Select(chat => (Guid?)chat.Id)
						   .FirstOrDefaultAsync(cancellationToken);

		return chatId is null
				   ? new NotFound()
				   : chatId.Value;
	}
}