using Jordnaer.Shared;

namespace Jordnaer.Extensions;

public static class ChatDtoExtensions
{
	public static bool HasSeveralPeople(this ChatDto chat) => chat.Recipients.Count > 2;

	/// <summary>
	/// The profile of the person you're writing with. <c>null</c> in a chat with several people.
	/// </summary>
	public static string? GetProfileUrl(this ChatDto chat, string currentUserId)
	{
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

		return chat.LastMessage.SenderId == currentUserId
				   ? $"Dig: {chat.LastMessage.Text}"
				   : chat.LastMessage.Text;
	}

	public static string GetDisplayName(this ChatDto chat, string currentUserId)
	{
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
