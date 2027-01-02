using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Jordnaer.Shared;

[Index(nameof(LastMessageSentUtc), IsDescending = [true])]
public class Chat
{
	[Key]
	[DatabaseGenerated(DatabaseGeneratedOption.None)]
	public Guid Id { get; set; }

	/// <summary>
	/// The display name of the chat.
	/// <para>
	/// If set to <c>null</c>, this defaults to a concatenated string of recipient names.
	/// </para>
	/// </summary>
	public string? DisplayName { get; set; }

	/// <summary>
	/// The group the chat belongs to. Its administrators take part for as long as they are administrators.
	/// </summary>
	public Guid? GroupId { get; set; }
	public Group? Group { get; set; }

	/// <summary>
	/// The person the group is writing with.
	/// Not a foreign key: it stays when the person's account is deleted, so the administrators can keep their replies.
	/// </summary>
	public string? GroupContactId { get; set; }

	public List<ChatMessage> Messages { get; set; } = [];
	public List<UserProfile> Recipients { get; set; } = [];

	public DateTime LastMessageSentUtc { get; set; }
	public DateTime StartedUtc { get; set; } = DateTime.UtcNow;
}

