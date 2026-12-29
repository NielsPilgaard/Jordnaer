using FluentAssertions;
using Jordnaer.Features.Membership;
using Jordnaer.Shared;
using Xunit;

namespace Jordnaer.Tests.Groups;

public class GroupInviteLinkRulesTests
{
	private static readonly DateTime Now = new(2026, 12, 29, 12, 0, 0, DateTimeKind.Utc);

	private static GroupInviteLink Link(int expiresInDays = 1, bool revoked = false) => new()
	{
		GroupId = Guid.NewGuid(),
		Token = "token",
		ExpiresAtUtc = Now.AddDays(expiresInDays),
		RevokedUtc = revoked ? Now.AddDays(-1) : null
	};

	private static GroupMembership Membership(MembershipStatus status, bool rejectedByGroup = false) => new()
	{
		GroupId = Guid.NewGuid(),
		UserProfileId = "user",
		MembershipStatus = status,
		RejectedByGroup = rejectedByGroup
	};

	[Fact]
	public void VisitorWithoutMembership_CanJoin() =>
		GroupInviteLinkRules.For(Link(), null, Now).Should().Be(GroupInviteLinkStatus.CanJoin);

	[Theory]
	[InlineData(MembershipStatus.Left)]
	[InlineData(MembershipStatus.PendingApprovalFromGroup)]
	[InlineData(MembershipStatus.PendingApprovalFromUser)]
	public void PersonTheGroupHasNotRejected_CanJoin(MembershipStatus status) =>
		GroupInviteLinkRules.For(Link(), Membership(status), Now).Should().Be(GroupInviteLinkStatus.CanJoin);

	[Theory]
	[InlineData(MembershipStatus.Rejected, true)]
	[InlineData(MembershipStatus.Rejected, false)]
	[InlineData(MembershipStatus.PendingApprovalFromGroup, true)]
	[InlineData(MembershipStatus.Left, true)]
	public void PersonTheGroupHasRejected_NeedsApproval(MembershipStatus status, bool rejectedByGroup) =>
		GroupInviteLinkRules.For(Link(), Membership(status, rejectedByGroup), Now)
			.Should().Be(GroupInviteLinkStatus.NeedsApproval);

	[Fact]
	public void ExpiredOrRevokedLink_IsClosed()
	{
		GroupInviteLinkRules.For(Link(expiresInDays: 0), null, Now).Should().Be(GroupInviteLinkStatus.Closed);
		GroupInviteLinkRules.For(Link(revoked: true), null, Now).Should().Be(GroupInviteLinkStatus.Closed);
	}

	[Fact]
	public void Member_IsRecognised_EvenIfTheLinkIsClosed() =>
		GroupInviteLinkRules.For(Link(revoked: true), Membership(MembershipStatus.Active), Now)
			.Should().Be(GroupInviteLinkStatus.AlreadyMember);
}
