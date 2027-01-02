using Jordnaer.Database;
using Jordnaer.Features.Membership;
using Jordnaer.Features.Notifications;
using Jordnaer.Shared;
using Microsoft.EntityFrameworkCore;

namespace Jordnaer.Features.Chat;

/// <summary>
/// Who takes part in a group's conversations: its current administrators, and the person they are writing with.
/// </summary>
public static class GroupChatParticipants
{
	/// <summary>
	/// Call this before saving a change to who administrates a group, so both are saved together.
	/// </summary>
	public static async Task UpdateGroupChatsAsync(this JordnaerDbContext context,
		GroupMembership membership,
		CancellationToken cancellationToken = default)
	{
		var userId = membership.UserProfileId;

		// Their own conversation with the group is theirs, whether or not they are an administrator
		var groupChats = context.Chats
			.Where(chat => chat.GroupId == membership.GroupId && chat.GroupContactId != userId);

		if (membership.IsAdministrator())
		{
			var missingChatIds = await groupChats
				.Where(chat => chat.Recipients.All(recipient => recipient.Id != userId))
				.Select(chat => chat.Id)
				.ToListAsync(cancellationToken);

			context.UserChats.AddRange(missingChatIds.Select(chatId => new UserChat { ChatId = chatId, UserProfileId = userId }));
			return;
		}

		var participations = await context.UserChats
			.Where(userChat => userChat.UserProfileId == userId && groupChats.Any(chat => chat.Id == userChat.ChatId))
			.ToListAsync(cancellationToken);
		if (participations.Count is 0)
		{
			return;
		}

		context.UserChats.RemoveRange(participations);

		// They quote the messages, and would be counted as unread forever
		var chatIds = participations.Select(userChat => userChat.ChatId.ToString()).ToList();
		var notifications = await context.Notifications
			.Where(notification => notification.RecipientId == userId &&
								   notification.SourceType == NotificationSourceType.Chat &&
								   chatIds.Contains(notification.SourceId!))
			.ToListAsync(cancellationToken);
		context.Notifications.RemoveRange(notifications);
	}
}
