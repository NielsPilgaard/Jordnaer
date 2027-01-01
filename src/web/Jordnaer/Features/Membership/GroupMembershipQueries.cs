using Jordnaer.Shared;

namespace Jordnaer.Features.Membership;

public static class GroupMembershipQueries
{
	/// <summary>
	/// The people who run a group right now. Former administrators keep their permission level, so the status must be checked too.
	/// </summary>
	public static IQueryable<GroupMembership> WhereAdministrator(this IQueryable<GroupMembership> memberships) =>
		memberships.Where(x => x.MembershipStatus == MembershipStatus.Active &&
							   (x.PermissionLevel == PermissionLevel.Admin ||
								x.OwnershipLevel == OwnershipLevel.Owner));
}
