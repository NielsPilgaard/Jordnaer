using Jordnaer.Database;
using Jordnaer.Features.Chat;
using Jordnaer.Features.Membership;
using Jordnaer.Features.Metrics;
using Jordnaer.Features.Notifications;
using Jordnaer.Shared;
using Jordnaer.Shared.Notifications;
using MassTransit;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace Jordnaer.Consumers;

public class StartChatConsumer(
	IDbContextFactory<JordnaerDbContext> contextFactory,
	ILogger<StartChatConsumer> logger,
	IHubContext<ChatHub, IChatHub> chatHub,
	INotificationService notificationService)
	: IConsumer<StartChat>
{
	public async Task Consume(ConsumeContext<StartChat> consumeContext)
	{
		logger.LogInformation("Consuming StartChat message. ChatId: {ChatId}", consumeContext.Message.Id);

		var chat = consumeContext.Message;

		await using var context = await contextFactory.CreateDbContextAsync(consumeContext.CancellationToken);

		// Two messages sent at the same time both start the conversation, so the second waits here and is added to the first
		await using var transaction = chat.Group?.Id is { } groupId
			? await context.LockGroupChatsAsync(groupId, consumeContext.CancellationToken)
			: null;

		if (chat.Group is not null)
		{
			if (await AddToExistingConversationAsync(context, consumeContext))
			{
				return;
			}

			var recipients = await context.UserProfiles
				.AsNoTracking()
				.Where(user => user.Id == chat.Group.ContactId ||
							   context.GroupMemberships
									  .WhereAdministrator()
									  .Any(x => x.GroupId == chat.Group.Id && x.UserProfileId == user.Id))
				.ToListAsync(consumeContext.CancellationToken);
			chat.Recipients.Clear();
			chat.Recipients.AddRange(recipients.Select(recipient => recipient.ToUserSlim()));
		}

		context.Chats.Add(new Chat
		{
			LastMessageSentUtc = chat.LastMessageSentUtc,
			Id = chat.Id,
			StartedUtc = chat.StartedUtc,
			Messages = chat.Messages.Select(message => message.ToChatMessage()).ToList(),
			DisplayName = chat.DisplayName,
			GroupId = chat.Group?.Id,
			GroupContactId = chat.Group?.ContactId
		});

		foreach (var recipient in chat.Recipients)
		{
			context.UserChats.Add(new UserChat
			{
				ChatId = chat.Id,
				UserProfileId = recipient.Id
			});
		}

		try
		{
			await context.SaveChangesAsync(consumeContext.CancellationToken);
			if (transaction is not null)
			{
				await transaction.CommitAsync(consumeContext.CancellationToken);
			}

			await chatHub.Clients.Users(chat.Recipients.Select(recipient => recipient.Id)).StartChat(chat);
		}
		catch (Exception exception)
		{
			logger.LogError(exception, "Exception occurred while processing {command} command", nameof(StartChat));
			throw;
		}

		// Get email preferences for non-initiator recipients
		var nonInitiatorIds = chat.Recipients
			.Where(r => r.Id != chat.InitiatorId)
			.Select(r => r.Id)
			.ToList();

		var recipientPreferences = await context.UserProfiles
			.AsNoTracking()
			.Where(p => nonInitiatorIds.Contains(p.Id))
			.Select(p => new { p.Id, p.ChatNotificationPreference })
			.ToListAsync(consumeContext.CancellationToken);

		var preferenceLookup = recipientPreferences.ToDictionary(p => p.Id, p => p.ChatNotificationPreference);

		// Create in-app notification for each non-initiator recipient
		var initiator = chat.Recipients.FirstOrDefault(r => r.Id == chat.InitiatorId);
		var senderName = initiator?.DisplayName ?? "Ny bruger";
		var senderImage = initiator?.ProfilePictureUrl;

		var alreadyNotifiedRecipientIds = (await context.Notifications
			.AsNoTracking()
			.Where(n => nonInitiatorIds.Contains(n.RecipientId)
				&& n.SourceType == NotificationSourceType.Chat
				&& n.SourceId == chat.Id.ToString())
			.Select(n => n.RecipientId)
			.ToListAsync(consumeContext.CancellationToken))
			.ToHashSet();

		foreach (var recipient in chat.Recipients.Where(r => r.Id != chat.InitiatorId))
		{
			if (alreadyNotifiedRecipientIds.Contains(recipient.Id))
			{
				continue;
			}

			try
			{
				// For new chats, send email if preference is FirstMessageOnly or AllMessages
				var preference = preferenceLookup.GetValueOrDefault(recipient.Id, ChatNotificationPreference.FirstMessageOnly);
				var sendEmail = preference is ChatNotificationPreference.FirstMessageOnly
					or ChatNotificationPreference.AllMessages;

				await notificationService.SendAsync(new CreateNotificationRequest
				{
					RecipientId = recipient.Id,
					Title = $"Ny besked fra {senderName}",
					ImageUrl = senderImage,
					LinkUrl = $"/chat/{chat.Id}",
					Type = NotificationType.ChatMessage,
					SourceType = NotificationSourceType.Chat,
					SourceId = chat.Id.ToString(),
					SendEmail = sendEmail,
					EmailSubject = $"Ny besked fra {senderName}"
				}, consumeContext.CancellationToken);
			}
			catch (Exception ex)
			{
				logger.LogError(ex, "Failed to send in-app notification to recipient {RecipientId} for chat {ChatId}",
					recipient.Id, chat.Id);
			}
		}

		JordnaerMetrics.ChatStartedSentCounter.Add(1);
	}

	/// <returns>Whether the person already had a conversation with the group.</returns>
	private static async Task<bool> AddToExistingConversationAsync(JordnaerDbContext context, ConsumeContext<StartChat> consumeContext)
	{
		var chat = consumeContext.Message;
		var existingChatId = await context.Chats
			.AsNoTracking()
			.Where(x => x.GroupId == chat.Group!.Id && x.GroupContactId == chat.Group.ContactId)
			.Select(x => (Guid?)x.Id)
			.FirstOrDefaultAsync(consumeContext.CancellationToken);
		if (existingChatId is null)
		{
			return false;
		}

		foreach (var message in chat.Messages)
		{
			await consumeContext.Publish(new SendMessage
			{
				Id = message.Id,
				ChatId = existingChatId.Value,
				SenderId = message.SenderId,
				Text = message.Text,
				SentUtc = message.SentUtc,
				AttachmentUrl = message.AttachmentUrl
			}, consumeContext.CancellationToken);
		}

		return true;
	}
}
