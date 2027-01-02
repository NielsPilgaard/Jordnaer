namespace Jordnaer.Shared;

public class ChatDto
{
	public Guid Id { get; init; }

	/// <summary>
	/// The display name of the chat.
	/// <para>
	/// This defaults to a concatenated string of recipient names.
	/// </para>
	/// </summary>
	public string? DisplayName { get; init; }

	public int UnreadMessageCount { get; set; }

	public List<ChatMessageDto> Messages { get; set; } = [];

	/// <summary>
	/// Known even when <see cref="Messages"/> hasn't been loaded. <c>null</c> until someone writes in the chat.
	/// </summary>
	public ChatMessageDto? LastMessage { get; set; }

	public List<UserSlim> Recipients { get; init; } = [];

	/// <summary>
	/// <c>null</c> unless this is a conversation with a group.
	/// </summary>
	public ChatGroupDto? Group { get; init; }

	/// <summary>
	/// Former administrators who have written in a conversation with a group.
	/// </summary>
	public List<UserSlim> FormerRecipients { get; init; } = [];

	public DateTime LastMessageSentUtc { get; init; }
	public DateTime StartedUtc { get; init; } = DateTime.UtcNow;

	/// <summary>
	/// Chats are listed by this, newest first.
	/// </summary>
	public DateTime LastActivityUtc => LastMessage?.SentUtc ?? StartedUtc;

	public bool HasUnreadMessages => UnreadMessageCount > 0;
}
