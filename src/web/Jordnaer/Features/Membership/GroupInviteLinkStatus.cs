using Jordnaer.Shared;

namespace Jordnaer.Features.Membership;

/// <summary>
/// What an invite link can do for the person who opened it.
/// </summary>
public enum GroupInviteLinkStatus
{
	CanJoin,
	AlreadyMember,
	Closed,
	NeedsApproval
}

public static class GroupInviteLinkRules
{
	public static bool IsOpen(GroupInviteLink link, DateTime utcNow) =>
		link.RevokedUtc is null && link.ExpiresAtUtc > utcNow;

	/// <param name="link">The opened link.</param>
	/// <param name="membership">The visitor's membership of the group, or null if they have none or are logged out.</param>
	/// <param name="utcNow">The current time.</param>
	public static GroupInviteLinkStatus For(GroupInviteLink link, GroupMembership? membership, DateTime utcNow)
	{
		if (membership?.MembershipStatus is MembershipStatus.Active)
		{
			return GroupInviteLinkStatus.AlreadyMember;
		}

		if (!IsOpen(link, utcNow))
		{
			return GroupInviteLinkStatus.Closed;
		}

		return membership is { RejectedByGroup: true } or { MembershipStatus: MembershipStatus.Rejected }
			? GroupInviteLinkStatus.NeedsApproval
			: GroupInviteLinkStatus.CanJoin;
	}
}
