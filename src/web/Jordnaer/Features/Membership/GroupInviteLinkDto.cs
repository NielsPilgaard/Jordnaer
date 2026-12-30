namespace Jordnaer.Features.Membership;

/// <summary>
/// What the page behind an invite link shows. Anyone with the link can see it, so keep the group's address out of it.
/// </summary>
public record GroupInviteLinkDto
{
	public required string GroupName { get; init; }
	public required string GroupShortDescription { get; init; }
	public string? GroupDescription { get; init; }
	public string? GroupProfilePictureUrl { get; init; }
	public required int MemberCount { get; init; }
	public required GroupInviteLinkStatus Status { get; init; }
}
