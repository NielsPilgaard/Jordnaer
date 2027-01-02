using System.Linq.Expressions;
using Jordnaer.Shared;

namespace Jordnaer.Features.Membership;

public static class GroupMembershipQueries
{
	private static readonly Expression<Func<GroupMembership, bool>> _isAdministrator =
		x => x.MembershipStatus == MembershipStatus.Active &&
			 (x.PermissionLevel == PermissionLevel.Admin ||
			  x.OwnershipLevel == OwnershipLevel.Owner);

	private static readonly Func<GroupMembership, bool> _isAdministratorCompiled = _isAdministrator.Compile();

	/// <summary>
	/// The people who run a group right now. Former administrators keep their permission level, so the status must be checked too.
	/// </summary>
	public static IQueryable<GroupMembership> WhereAdministrator(this IQueryable<GroupMembership> memberships) =>
		memberships.Where(_isAdministrator);

	/// <inheritdoc cref="WhereAdministrator"/>
	public static bool IsAdministrator(this GroupMembership membership) => _isAdministratorCompiled(membership);
}
