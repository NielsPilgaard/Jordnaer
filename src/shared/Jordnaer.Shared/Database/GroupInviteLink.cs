using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Jordnaer.Shared;

/// <summary>
/// A link that lets anyone who has it join the group without approval.
/// <see cref="PendingGroupInvite"/> is for one email address.
/// </summary>
[Index(nameof(Token), IsUnique = true)]
public class GroupInviteLink
{
	[Key]
	[DatabaseGenerated(DatabaseGeneratedOption.Identity)]
	public Guid Id { get; set; }

	[ForeignKey(nameof(Group))]
	public required Guid GroupId { get; set; }
	public Group Group { get; set; } = null!;

	/// <summary>
	/// Stored as is, because admins must be able to see the link again.
	/// </summary>
	[Required]
	[MaxLength(64)]
	public required string Token { get; set; }

	/// <summary>
	/// The admin who created the link. Null if their account is deleted.
	/// </summary>
	[ForeignKey(nameof(CreatedByUser))]
	[MaxLength(450)]
	public string? CreatedByUserId { get; set; }
	public UserProfile? CreatedByUser { get; set; }

	public DateTime CreatedUtc { get; set; }
	public required DateTime ExpiresAtUtc { get; set; }
	public DateTime? RevokedUtc { get; set; }

	/// <summary>
	/// How many people have joined with the link.
	/// </summary>
	public int UseCount { get; set; }
}
