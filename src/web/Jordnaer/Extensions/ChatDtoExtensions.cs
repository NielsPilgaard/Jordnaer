using Jordnaer.Shared;

namespace Jordnaer.Extensions;

public static class ChatDtoExtensions
{
	private const string FormerUserName = "Tidligere bruger";

	public static bool HasSeveralPeople(this ChatDto chat) => chat.Group is not null || chat.Recipients.Count > 2;

	/// <summary>
	/// Whether you're writing to a group, and not to a person on behalf of it.
	/// </summary>
	public static bool IsWithGroup(this ChatDto chat, string currentUserId) => chat.Group?.ContactId == currentUserId;

	/// <summary>
	/// Which side of a conversation with a group you're on. <c>null</c> in other chats.
	/// </summary>
	public static string? GetGroupDescription(this ChatDto chat, string currentUserId) => chat switch
	{
		{ Group: null } => null,
		{ Group.Id: null } when chat.IsWithGroup(currentUserId) => "Gruppen er slettet",
		{ Group.Id: null } => $"Skrev til {chat.Group.Name}, som er slettet",
		_ when chat.IsWithGroup(currentUserId) => "Gruppens administratorer",
		_ => $"Skriver til {chat.Group.Name}"
	};

	/// <summary>
	/// <c>null</c> when the account has been deleted.
	/// </summary>
	public static UserSlim? GetSender(this ChatDto chat, string senderId) =>
		chat.Recipients.Concat(chat.FormerRecipients).FirstOrDefault(person => person.Id == senderId);

	private static UserSlim? GetGroupContact(this ChatDto chat) =>
		chat.Recipients.FirstOrDefault(recipient => recipient.Id == chat.Group?.ContactId);

	/// <summary>
	/// The page of the person or group you're writing with. <c>null</c> in other chats with several people.
	/// </summary>
	public static string? GetProfileUrl(this ChatDto chat, string currentUserId)
	{
		if (chat.Group is not null)
		{
			if (chat.IsWithGroup(currentUserId))
			{
				return chat.Group.Id is null ? null : $"/groups/{Uri.EscapeDataString(chat.Group.Name)}";
			}

			return chat.GetGroupContact()?.GetProfileUrl();
		}

		if (chat.HasSeveralPeople())
		{
			return null;
		}

		var person = chat.Recipients.FirstOrDefault(recipient => recipient.Id != currentUserId) ?? chat.Recipients.FirstOrDefault();

		return person?.GetProfileUrl();
	}

	public static string? GetProfileUrl(this UserSlim person) =>
		string.IsNullOrEmpty(person.UserName) ? null : $"/{Uri.EscapeDataString(person.UserName)}";

	public static string GetChatImage(this ChatDto chat, string currentUserId)
	{
		if (chat.Group is not null)
		{
			var pictureUrl = chat.IsWithGroup(currentUserId)
				? chat.Group.ProfilePictureUrl
				: chat.GetGroupContact()?.ProfilePictureUrl;

			return pictureUrl ?? ProfileConstants.Default_Profile_Picture;
		}

		if (chat.Recipients.Count > 1)
		{
			return chat.Recipients
					   .FirstOrDefault(recipient =>
						   recipient.Id != currentUserId)?.ProfilePictureUrl
				   ?? ProfileConstants.Default_Profile_Picture;
		}

		return chat.Recipients.FirstOrDefault()?.ProfilePictureUrl ?? ProfileConstants.Default_Profile_Picture;
	}

	/// <summary>
	/// What the chat list shows below the name.
	/// </summary>
	public static string GetLastMessageText(this ChatDto chat, string currentUserId)
	{
		if (chat.LastMessage is null)
		{
			return "Ingen beskeder endnu";
		}

		if (chat.LastMessage.SenderId == currentUserId)
		{
			return $"Dig: {chat.LastMessage.Text}";
		}

		return chat.Group is not null && chat.GetSender(chat.LastMessage.SenderId) is { } sender
				   ? $"{sender.DisplayName.Split(' ')[0]}: {chat.LastMessage.Text}"
				   : chat.LastMessage.Text;
	}

	public static string GetDisplayName(this ChatDto chat, string currentUserId)
	{
		if (chat.Group is not null)
		{
			return chat.IsWithGroup(currentUserId)
				? chat.Group.Name
				: chat.GetGroupContact()?.DisplayName ?? FormerUserName;
		}

		if (chat.DisplayName is not null)
		{
			return chat.DisplayName;
		}

		// If there is only 1 recipient, it's a chat with the current user itself
		if (chat.Recipients.Count is 1)
		{
			return chat.Recipients[0].DisplayName;
		}

		var recipients = chat.Recipients.Where(recipient => recipient.Id != currentUserId).ToArray();
		if (recipients.Length > 3)
		{
			const int recipientNamesToDisplay = 3;
			return $"{string.Join(", ", recipients
				.Take(recipientNamesToDisplay)
				.Select(user => user.DisplayName.Split(' ')[0]))} og {chat.Recipients.Count - recipientNamesToDisplay} andre";
		}

		return string.Join(", ", recipients.Select(user => user.DisplayName));
	}
}
