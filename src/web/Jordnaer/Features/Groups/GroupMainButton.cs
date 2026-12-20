using Jordnaer.Shared;

namespace Jordnaer.Features.Groups;

/// <summary>
/// The one filled button at the top of the group page.
/// </summary>
public enum GroupMainButton
{
	SignUp,
	Join,
	RequestSent,
	AcceptInvite,
	WritePost,
	Invite
}

public static class GroupMainButtonRules
{
	public static GroupMainButton For(bool isLoggedIn, GroupMembershipDto? membership)
	{
		if (!isLoggedIn)
		{
			return GroupMainButton.SignUp;
		}

		return membership?.MembershipStatus switch
		{
			MembershipStatus.Active when membership.OwnershipLevel is OwnershipLevel.Owner ||
										 membership.PermissionLevel is PermissionLevel.Admin => GroupMainButton.Invite,
			MembershipStatus.Active => GroupMainButton.WritePost,
			MembershipStatus.PendingApprovalFromGroup => GroupMainButton.RequestSent,
			MembershipStatus.PendingApprovalFromUser => GroupMainButton.AcceptInvite,
			_ => GroupMainButton.Join
		};
	}
}
