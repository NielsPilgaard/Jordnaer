namespace Jordnaer.Shared;

/// <summary>
/// The group in a conversation between a group and one person.
/// </summary>
public class ChatGroupDto
{
	/// <summary>
	/// <c>null</c> when the group has been deleted.
	/// </summary>
	public required Guid? Id { get; init; }

	public required string Name { get; init; }

	public string? ProfilePictureUrl { get; init; }

	/// <summary>
	/// The person the group is writing with. Everyone else in the chat is an administrator.
	/// </summary>
	public required string ContactId { get; init; }
}
