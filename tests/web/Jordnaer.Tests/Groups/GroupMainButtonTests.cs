using FluentAssertions;
using Jordnaer.Features.Groups;
using Jordnaer.Shared;
using Xunit;

namespace Jordnaer.Tests.Groups;

[Trait("Category", "UnitTest")]
public class GroupMainButtonTests
{
	private static GroupMembershipDto CreateMembership(
		MembershipStatus status,
		PermissionLevel permission = PermissionLevel.Write,
		OwnershipLevel ownership = OwnershipLevel.Member) => new()
		{
			UserDisplayName = "Anna",
			UserProfileId = "anna",
			GroupId = Guid.NewGuid(),
			MembershipStatus = status,
			PermissionLevel = permission,
			OwnershipLevel = ownership
		};

	[Fact]
	public void LoggedOut_SignsUp() =>
		GroupMainButtonRules.For(isLoggedIn: false, membership: null).Should().Be(GroupMainButton.SignUp);

	[Fact]
	public void NotAMember_Joins() =>
		GroupMainButtonRules.For(isLoggedIn: true, membership: null).Should().Be(GroupMainButton.Join);

	[Theory]
	[InlineData(MembershipStatus.PendingApprovalFromGroup, GroupMainButton.RequestSent)]
	[InlineData(MembershipStatus.PendingApprovalFromUser, GroupMainButton.AcceptInvite)]
	[InlineData(MembershipStatus.Active, GroupMainButton.WritePost)]
	[InlineData(MembershipStatus.Left, GroupMainButton.Join)]
	[InlineData(MembershipStatus.Rejected, GroupMainButton.Join)]
	public void MembershipStatus_DecidesTheButton(MembershipStatus status, GroupMainButton expected) =>
		GroupMainButtonRules.For(isLoggedIn: true, CreateMembership(status)).Should().Be(expected);

	[Theory]
	[InlineData(PermissionLevel.Admin, OwnershipLevel.Member)]
	[InlineData(PermissionLevel.Write, OwnershipLevel.Owner)]
	public void AdminOrOwner_Invites(PermissionLevel permission, OwnershipLevel ownership) =>
		GroupMainButtonRules.For(isLoggedIn: true, CreateMembership(MembershipStatus.Active, permission, ownership))
							.Should().Be(GroupMainButton.Invite);

	[Fact]
	public void AdminWhoLeft_IsNoLongerAnAdmin() =>
		GroupMainButtonRules.For(isLoggedIn: true, CreateMembership(MembershipStatus.Left, PermissionLevel.Admin))
							.Should().Be(GroupMainButton.Join);
}
