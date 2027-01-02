namespace Jordnaer.Shared;

public class StartChat
{
	public Guid Id { get; init; }

	public required string InitiatorId { get; init; }

	/// <summary>
	/// The display name of the chat.
	/// <para>
	/// This defaults to a concatenated string of recipient names.
	/// </para>
	/// </summary>
	public string? DisplayName { get; init; }

	public List<ChatMessageDto> Messages { get; set; } = [];

	/// <summary>
	/// Leave it empty in a conversation with a group. It's filled in when the chat is saved.
	/// </summary>
	public List<UserSlim> Recipients { get; init; } = [];

	/// <inheritdoc cref="ChatDto.Group"/>
	public ChatGroupDto? Group { get; init; }

	public DateTime LastMessageSentUtc { get; init; }
	public DateTime StartedUtc { get; init; } = DateTime.UtcNow;
}
