using FluentAssertions;
using Jordnaer.Database;
using Jordnaer.Features.Groups;
using Jordnaer.Features.Notifications;
using Jordnaer.Shared;
using Jordnaer.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using NSubstitute;
using OneOf;
using OneOf.Types;
using Xunit;

namespace Jordnaer.Tests.Groups;

[Trait("Category", "IntegrationTest")]
[Collection(nameof(SqlServerContainerCollection))]
public class GroupRequestTests(SqlServerContainer<JordnaerDbContext> sqlServerContainer) : GroupTestBase(sqlServerContainer)
{
	[Fact]
	public async Task WithdrawnRequest_IsGoneForTheAdministrators()
	{
		await RequestAsync();
		(await GetNotificationsAsync(NotificationType.GroupMembershipRequest)).Should().HaveCount(2);

		var result = await MembershipServiceFor(_applicantId).WithdrawRequestAsync(_group.Id);

		result.IsT0.Should().BeTrue();
		(await GetMembershipAsync(_applicantId)).MembershipStatus.Should().Be(MembershipStatus.Left);
		(await GetNotificationsAsync(NotificationType.GroupMembershipRequest)).Should().BeEmpty();
		(await GroupServiceFor(_ownerId).GetGroupMembershipsAsync(_group.Name))
			.Should().NotContain(x => x.UserProfileId == _applicantId);
	}

	[Fact]
	public async Task WithdrawnRequest_DisappearsFromOpenNotificationLists()
	{
		await RequestAsync();
		var notification = (await GetNotificationsAsync(NotificationType.GroupMembershipRequest)).Single(x => x.RecipientId == _ownerId);

		await MembershipServiceFor(_applicantId).WithdrawRequestAsync(_group.Id);

		await _hubContext.Clients.User(_ownerId).Received(1)
			.NotificationsDeleted(Arg.Is<List<Guid>>(ids => ids.Single() == notification.Id));
	}

	[Fact]
	public async Task WithdrawingARequest_LeavesOtherPeoplesRequestsAlone()
	{
		await RequestAsync();
		var otherId = await AddUserAsync();
		await MembershipServiceFor(otherId).RequestMembership(_group.Name);

		await MembershipServiceFor(_applicantId).WithdrawRequestAsync(_group.Id);

		(await GetMembershipAsync(otherId)).MembershipStatus.Should().Be(MembershipStatus.PendingApprovalFromGroup);
		(await GetNotificationsAsync(NotificationType.GroupMembershipRequest)).Should().HaveCount(2);
	}

	[Theory]
	[InlineData(MembershipStatus.Active)]
	[InlineData(MembershipStatus.PendingApprovalFromUser)]
	[InlineData(MembershipStatus.Rejected)]
	[InlineData(MembershipStatus.Left)]
	public async Task Request_CanOnlyBeWithdrawn_WhileItIsPending(MembershipStatus status)
	{
		await AddMembershipAsync(_applicantId, status);

		var result = await MembershipServiceFor(_applicantId).WithdrawRequestAsync(_group.Id);

		result.IsT1.Should().BeTrue();
		(await GetMembershipAsync(_applicantId)).MembershipStatus.Should().Be(status);
	}

	[Fact]
	public async Task RejectedPerson_WhoWithdrawsANewRequest_StillNeedsApproval()
	{
		await RequestAsync();
		await AnswerAsync(_ownerId, MembershipStatus.Rejected);
		await RequestAsync();

		await MembershipServiceFor(_applicantId).WithdrawRequestAsync(_group.Id);

		(await GetMembershipAsync(_applicantId)).RejectedByGroup.Should().BeTrue();
	}

	[Fact]
	public async Task WithdrawnRequest_CannotBeApproved_FromAnOutdatedPage()
	{
		await RequestAsync();
		await MembershipServiceFor(_applicantId).WithdrawRequestAsync(_group.Id);

		var result = await AnswerAsync(_ownerId, MembershipStatus.Active);

		result.IsT1.Should().BeTrue();
		(await GetMembershipAsync(_applicantId)).MembershipStatus.Should().Be(MembershipStatus.Left);
	}

	[Fact]
	public async Task SecondAdministratorToAnswer_ChangesNothing()
	{
		await RequestAsync();
		(await AnswerAsync(_ownerId, MembershipStatus.Active)).IsT0.Should().BeTrue();

		var result = await AnswerAsync(_adminId, MembershipStatus.Rejected);

		result.AsT1.Value.Should().Be("Anmodningen er allerede besvaret eller trukket tilbage.");
		(await GetMembershipAsync(_applicantId)).MembershipStatus.Should().Be(MembershipStatus.Active);
		(await GetNotificationsAsync(NotificationType.GroupMembershipRejected)).Should().BeEmpty();
	}

	[Fact]
	public async Task AdministratorsAnsweringAtTheSameTime_OnlyTheFirstCounts()
	{
		await RequestAsync();
		OneOf<Success, Error<string>> second = default;
		var interceptor = new DuringFirstSave(async () => second = await AnswerAsync(_ownerId, MembershipStatus.Active));

		var first = await AnswerAsync(_adminId, MembershipStatus.Rejected, interceptor);
		await interceptor.Started;

		first.IsT0.Should().BeTrue();
		second.AsT1.Value.Should().Be("Anmodningen er allerede besvaret eller trukket tilbage.");
		(await GetMembershipAsync(_applicantId)).MembershipStatus.Should().Be(MembershipStatus.Rejected);
		(await GetNotificationsAsync(NotificationType.GroupMembershipApproved)).Should().BeEmpty();
	}

	[Fact]
	public async Task RequestWithdrawnWhileItIsAnswered_IsNotApproved()
	{
		await RequestAsync();
		var interceptor = new DuringFirstSave(() => MembershipServiceFor(_applicantId).WithdrawRequestAsync(_group.Id));

		var result = await AnswerAsync(_ownerId, MembershipStatus.Active, interceptor);

		result.AsT1.Value.Should().Be("Anmodningen er allerede besvaret eller trukket tilbage.");
		(await GetMembershipAsync(_applicantId)).MembershipStatus.Should().Be(MembershipStatus.Left);
		(await GetNotificationsAsync(NotificationType.GroupMembershipApproved)).Should().BeEmpty();
	}

	[Theory]
	[InlineData(MembershipStatus.Active, NotificationType.GroupMembershipApproved)]
	[InlineData(MembershipStatus.Rejected, NotificationType.GroupMembershipRejected)]
	public async Task Answer_MarksTheRequestAsReadForAllAdministrators(MembershipStatus answer, NotificationType answerType)
	{
		await RequestAsync();

		await AnswerAsync(_ownerId, answer);

		var requests = await GetNotificationsAsync(NotificationType.GroupMembershipRequest);
		requests.Select(x => x.RecipientId).Should().BeEquivalentTo([_ownerId, _adminId]);
		requests.Should().OnlyContain(x => x.IsRead);
		(await GetNotificationsAsync(answerType)).Should().ContainSingle()
			.Which.Should().Match<Notification>(x => x.RecipientId == _applicantId && !x.IsRead);
	}

	[Theory]
	[InlineData(MembershipStatus.Left, PermissionLevel.Admin)]
	[InlineData(MembershipStatus.Rejected, PermissionLevel.Admin)]
	[InlineData(MembershipStatus.Active, PermissionLevel.Write)]
	public async Task OnlyCurrentAdministrators_CanAnswer(MembershipStatus status, PermissionLevel permissionLevel)
	{
		var otherId = await AddUserAsync();
		await AddMembershipAsync(otherId, status, permissionLevel);
		await RequestAsync();

		var result = await AnswerAsync(otherId, MembershipStatus.Active);

		result.IsT1.Should().BeTrue();
		(await GetMembershipAsync(_applicantId)).MembershipStatus.Should().Be(MembershipStatus.PendingApprovalFromGroup);
	}

	[Theory]
	[InlineData(MembershipStatus.Left)]
	[InlineData(MembershipStatus.Rejected)]
	public async Task FormerAdministrator_WhoAsksToJoinAgain_ComesBackAsAnOrdinaryMember(MembershipStatus status)
	{
		await AddMembershipAsync(_applicantId, status, PermissionLevel.Admin);

		await RequestAsync();

		var membership = await GetMembershipAsync(_applicantId);
		membership.PermissionLevel.Should().Be(PermissionLevel.Write);
		membership.OwnershipLevel.Should().Be(OwnershipLevel.Member);
	}

	private async Task RequestAsync() =>
		(await MembershipServiceFor(_applicantId).RequestMembership(_group.Name)).IsT0.Should().BeTrue();

	/// <summary>
	/// Answers as someone whose page shows the request as pending.
	/// </summary>
	private Task<OneOf<Success, Error<string>>> AnswerAsync(string userId, MembershipStatus answer, IInterceptor? interceptor = null) =>
		GroupServiceFor(userId, interceptor).UpdateMembership(new GroupMembershipDto
		{
			GroupId = _group.Id,
			UserProfileId = _applicantId,
			UserDisplayName = _applicantId,
			MembershipStatus = answer,
			PermissionLevel = PermissionLevel.Write,
			OwnershipLevel = OwnershipLevel.Member
		}, MembershipStatus.PendingApprovalFromGroup);

	private async Task<List<Notification>> GetNotificationsAsync(NotificationType type)
	{
		await using var context = _sqlServerContainer.CreateContext();
		return await context.Notifications.AsNoTracking()
			.Where(x => x.Type == type && x.SourceId!.StartsWith(_group.Id.ToString()))
			.ToListAsync();
	}
}
