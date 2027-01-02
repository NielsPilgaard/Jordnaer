using System.Data.Common;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using FluentAssertions;
using Jordnaer.Database;
using Jordnaer.Extensions;
using Jordnaer.Features.Authentication;
using Jordnaer.Features.Email;
using Jordnaer.Features.Groups;
using Jordnaer.Features.Membership;
using Jordnaer.Features.Metrics;
using Jordnaer.Features.Notifications;
using Jordnaer.Shared;
using Jordnaer.Shared.Notifications;
using Jordnaer.Tests.Infrastructure;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using Serilog;
using Xunit;
using Claim = System.Security.Claims.Claim;

namespace Jordnaer.Tests.Groups;

[Trait("Category", "IntegrationTest")]
[Collection(nameof(SqlServerContainerCollection))]
public class GroupInviteLinkTests(SqlServerContainer<JordnaerDbContext> sqlServerContainer) : IAsyncLifetime
{
	private readonly Group _group = new() { Id = Guid.NewGuid(), Name = $"{Guid.NewGuid()}", ShortDescription = "Vi leger sammen" };
	private string _ownerId = "";
	private string _visitorId = "";

	public async Task InitializeAsync()
	{
		await using (var context = sqlServerContainer.CreateContext())
		{
			context.Groups.Add(_group);
			await context.SaveChangesAsync();
		}

		_ownerId = await AddUserAsync();
		_visitorId = await AddUserAsync();
		await AddMembershipAsync(_ownerId, MembershipStatus.Active, PermissionLevel.Admin, OwnershipLevel.Owner);
	}

	public Task DisposeAsync() => Task.CompletedTask;

	[Fact]
	public async Task Visitor_BecomesActiveMember_WithoutApproval()
	{
		var link = await CreateLinkAsync();
		using var counter = new CountingListener(JordnaerMetrics.GroupJoinsCounter, new("source", "link"));

		var result = await MembershipServiceFor(_visitorId).JoinWithInviteLinkAsync(link.Token);

		result.IsT0.Should().BeTrue();
		var membership = await GetMembershipAsync(_visitorId);
		membership!.MembershipStatus.Should().Be(MembershipStatus.Active);
		membership.PermissionLevel.Should().Be(PermissionLevel.Write);
		membership.OwnershipLevel.Should().Be(OwnershipLevel.Member);
		counter.Total.Should().Be(1);
		(await GetLinkAsync(link.Id)).UseCount.Should().Be(1);
	}

	[Fact]
	public async Task Link_OnlyGivesAccessToItsOwnGroup()
	{
		var otherGroup = new Group { Id = Guid.NewGuid(), Name = $"{Guid.NewGuid()}", ShortDescription = "En anden" };
		await using var context = sqlServerContainer.CreateContext();
		context.Groups.Add(otherGroup);
		await context.SaveChangesAsync();

		await MembershipServiceFor(_visitorId).JoinWithInviteLinkAsync((await CreateLinkAsync()).Token);

		var groupIds = await context.GroupMemberships.Where(x => x.UserProfileId == _visitorId).Select(x => x.GroupId).ToListAsync();
		groupIds.Should().Equal(_group.Id);
	}

	[Fact]
	public async Task Member_IsNotCountedAgain()
	{
		var link = await CreateLinkAsync();
		var service = MembershipServiceFor(_visitorId);
		await service.JoinWithInviteLinkAsync(link.Token);

		var result = await service.JoinWithInviteLinkAsync(link.Token);

		result.AsT1.Value.Should().Be(GroupInviteLinkStatus.AlreadyMember);
		(await GetLinkAsync(link.Id)).UseCount.Should().Be(1);
	}

	[Fact]
	public async Task FormerAdmin_ComesBackAsOrdinaryMember()
	{
		var link = await CreateLinkAsync();
		await AddMembershipAsync(_visitorId, MembershipStatus.Left, PermissionLevel.Admin, OwnershipLevel.InheritsOwnership);

		await MembershipServiceFor(_visitorId).JoinWithInviteLinkAsync(link.Token);

		var membership = await GetMembershipAsync(_visitorId);
		membership!.MembershipStatus.Should().Be(MembershipStatus.Active);
		membership.PermissionLevel.Should().Be(PermissionLevel.Write);
		membership.OwnershipLevel.Should().Be(OwnershipLevel.Member);
	}

	[Theory]
	[InlineData(MembershipStatus.Active)]
	[InlineData(MembershipStatus.PendingApprovalFromGroup)]
	public async Task PersonRemovedOrRejectedByAdmin_CanNotUseTheLink_NotEvenAfterAskingToJoinAgain(MembershipStatus before)
	{
		var link = await CreateLinkAsync();
		await AddMembershipAsync(_visitorId, before);
		await SetStatusAsAdminAsync(MembershipStatus.Rejected);
		var service = MembershipServiceFor(_visitorId);

		(await service.JoinWithInviteLinkAsync(link.Token)).AsT1.Value.Should().Be(GroupInviteLinkStatus.NeedsApproval);

		await service.RequestMembership(_group.Name);

		(await service.JoinWithInviteLinkAsync(link.Token)).AsT1.Value.Should().Be(GroupInviteLinkStatus.NeedsApproval);
		(await GetMembershipAsync(_visitorId))!.MembershipStatus.Should().Be(MembershipStatus.PendingApprovalFromGroup);
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public async Task RejectedPerson_CanUseTheLink_OnceAnAdminLetsThemInOrInvitesThem(bool letsThemIn)
	{
		var link = await CreateLinkAsync();
		await AddMembershipAsync(_visitorId, MembershipStatus.Active);
		await SetStatusAsAdminAsync(MembershipStatus.Rejected);
		var service = MembershipServiceFor(_visitorId);

		if (letsThemIn)
		{
			await SetStatusAsAdminAsync(MembershipStatus.Active);
			await service.LeaveMembership(_group.Name);
		}
		else
		{
			await MembershipServiceFor(_ownerId).InviteUserToGroupAsync(_group.Id, _visitorId);
		}

		(await service.JoinWithInviteLinkAsync(link.Token)).IsT0.Should().BeTrue();
	}

	[Fact]
	public async Task RevokedLink_CanNotBeUsed_AndIsReplacedByANewOne()
	{
		var link = await CreateLinkAsync();
		var admin = MembershipServiceFor(_ownerId);

		(await admin.RevokeInviteLinkAsync(_group.Id)).IsT0.Should().BeTrue();

		(await MembershipServiceFor(_visitorId).JoinWithInviteLinkAsync(link.Token)).AsT1.Value.Should().Be(GroupInviteLinkStatus.Closed);
		(await GetMembershipAsync(_visitorId)).Should().BeNull();
		(await admin.GetInviteLinkAsync(_group.Id)).IsT1.Should().BeTrue();
		(await CreateLinkAsync()).Token.Should().NotBe(link.Token);
	}

	[Fact]
	public async Task ExpiredLink_CanNotBeUsed_AndIsReplacedByANewOne()
	{
		var link = await CreateLinkAsync();
		await using (var context = sqlServerContainer.CreateContext())
		{
			await context.GroupInviteLinks.Where(x => x.Id == link.Id)
				.ExecuteUpdateAsync(x => x.SetProperty(y => y.ExpiresAtUtc, DateTime.UtcNow.AddMinutes(-1)));
		}

		(await MembershipServiceFor(_visitorId).JoinWithInviteLinkAsync(link.Token)).AsT1.Value.Should().Be(GroupInviteLinkStatus.Closed);
		(await GetMembershipAsync(_visitorId)).Should().BeNull();
		(await CreateLinkAsync()).Token.Should().NotBe(link.Token);
	}

	[Fact]
	public async Task UnknownToken_IsNotFound()
	{
		(await MembershipServiceFor(_visitorId).JoinWithInviteLinkAsync("findes-ikke")).IsT2.Should().BeTrue();
		(await MembershipServiceFor(_visitorId).OpenInviteLinkAsync("findes-ikke")).IsT1.Should().BeTrue();
	}

	[Fact]
	public async Task LoggedOutVisitor_CanSeeTheInvitation_ButNotJoin()
	{
		var link = await CreateLinkAsync();
		var service = MembershipServiceFor(null);

		var invite = (await service.OpenInviteLinkAsync(link.Token)).AsT0;

		invite.GroupName.Should().Be(_group.Name);
		invite.MemberCount.Should().Be(1);
		invite.Status.Should().Be(GroupInviteLinkStatus.CanJoin);
		(await service.JoinWithInviteLinkAsync(link.Token)).IsT3.Should().BeTrue();
	}

	[Fact]
	public async Task Admins_ShareOneLink_ThatLastsNinetyDays()
	{
		var link = await CreateLinkAsync();

		(await CreateLinkAsync()).Id.Should().Be(link.Id);
		(await MembershipServiceFor(_ownerId).GetInviteLinkAsync(_group.Id)).AsT0.Token.Should().Be(link.Token);
		link.Token.Should().MatchRegex("^[0-9a-f]{32}$", "that is 128 random bits");
		link.ExpiresAtUtc.Should().BeCloseTo(DateTime.UtcNow.AddDays(90), TimeSpan.FromMinutes(1));
	}

	[Theory]
	[InlineData(null, PermissionLevel.None)]
	[InlineData(MembershipStatus.Active, PermissionLevel.Write)]
	[InlineData(MembershipStatus.Rejected, PermissionLevel.Admin)]
	[InlineData(MembershipStatus.Left, PermissionLevel.Admin)]
	public async Task OnlyActiveAdmins_CanSeeCreateAndRevoke(MembershipStatus? status, PermissionLevel permissionLevel)
	{
		var link = await CreateLinkAsync();
		if (status is not null)
		{
			await AddMembershipAsync(_visitorId, status.Value, permissionLevel);
		}

		var service = MembershipServiceFor(_visitorId);

		(await service.GetInviteLinkAsync(_group.Id)).IsT2.Should().BeTrue();
		(await service.CreateInviteLinkAsync(_group.Id)).IsT1.Should().BeTrue();
		(await service.RevokeInviteLinkAsync(_group.Id)).IsT1.Should().BeTrue();
		(await GetLinkAsync(link.Id)).RevokedUtc.Should().BeNull();
	}

	[Fact]
	public async Task PersonRejectedWhileJoining_StaysRejected()
	{
		var link = await CreateLinkAsync();
		await AddMembershipAsync(_visitorId, MembershipStatus.PendingApprovalFromGroup);
		var service = MembershipServiceFor(_visitorId,
			interceptor: new BeforeUpdate("GroupMemberships", () => SetStatusAsAdminAsync(MembershipStatus.Rejected)));

		var result = await service.JoinWithInviteLinkAsync(link.Token);

		result.AsT1.Value.Should().Be(GroupInviteLinkStatus.NeedsApproval);
		(await GetMembershipAsync(_visitorId))!.MembershipStatus.Should().Be(MembershipStatus.Rejected);
		(await GetLinkAsync(link.Id)).UseCount.Should().Be(0);
	}

	[Theory]
	[InlineData(null)]
	[InlineData(MembershipStatus.Left)]
	public async Task LinkRevokedWhileJoining_CanNotBeUsed(MembershipStatus? before)
	{
		var link = await CreateLinkAsync();
		if (before is not null)
		{
			await AddMembershipAsync(_visitorId, before.Value);
		}

		var service = MembershipServiceFor(_visitorId,
			interceptor: new BeforeUpdate("GroupInviteLinks", () => MembershipServiceFor(_ownerId).RevokeInviteLinkAsync(_group.Id)));

		var result = await service.JoinWithInviteLinkAsync(link.Token);

		result.AsT1.Value.Should().Be(GroupInviteLinkStatus.Closed);
		((await GetMembershipAsync(_visitorId))?.MembershipStatus).Should().Be(before);
		(await GetLinkAsync(link.Id)).UseCount.Should().Be(0);
	}

	[Fact]
	public async Task PersonJoiningTwiceAtOnce_IsCountedOnce()
	{
		var link = await CreateLinkAsync();
		await AddMembershipAsync(_visitorId, MembershipStatus.Left);
		using var counter = new CountingListener(JordnaerMetrics.GroupJoinsCounter, new("source", "link"));
		var service = MembershipServiceFor(_visitorId,
			interceptor: new BeforeUpdate("GroupMemberships", () => MembershipServiceFor(_visitorId).JoinWithInviteLinkAsync(link.Token)));

		var result = await service.JoinWithInviteLinkAsync(link.Token);

		result.AsT1.Value.Should().Be(GroupInviteLinkStatus.AlreadyMember);
		counter.Total.Should().Be(1);
		(await GetLinkAsync(link.Id)).UseCount.Should().Be(1);
	}

	[Theory]
	[InlineData(null)]
	[InlineData(MembershipStatus.Left)]
	public async Task Join_IsUndone_WhenItCanNotBeCounted(MembershipStatus? before)
	{
		var link = await CreateLinkAsync();
		if (before is not null)
		{
			await AddMembershipAsync(_visitorId, before.Value);
		}

		using var counter = new CountingListener(JordnaerMetrics.GroupJoinsCounter, new("source", "link"));
		var service = MembershipServiceFor(_visitorId,
			interceptor: new BeforeUpdate("GroupInviteLinks", () => throw new InvalidOperationException("The database is gone")));

		var result = await service.JoinWithInviteLinkAsync(link.Token);

		result.IsT3.Should().BeTrue();
		((await GetMembershipAsync(_visitorId))?.MembershipStatus).Should().Be(before);
		counter.Total.Should().Be(0);
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task InvitedPerson_WhoUsesTheLink_HasTheirInvitationNotificationCleared(bool clearingFails)
	{
		var link = await CreateLinkAsync();
		await AddMembershipAsync(_visitorId, MembershipStatus.PendingApprovalFromUser);
		var notificationService = Substitute.For<INotificationService>();
		if (clearingFails)
		{
			notificationService.MarkSourceAsReadAsync(default!, default!, default!, default)
				.ReturnsForAnyArgs(_ => throw new InvalidOperationException());
		}

		var result = await MembershipServiceFor(_visitorId, notificationService).JoinWithInviteLinkAsync(link.Token);

		result.IsT0.Should().BeTrue();
		await notificationService.Received(1).MarkSourceAsReadAsync(
			_visitorId, NotificationSourceType.GroupInvitation, _group.Id.ToString(), Arg.Any<CancellationToken>());
	}

	[Fact]
	public async Task RejectedPerson_CanUseTheLink_OnceTheyHaveAcceptedAnEmailInvitation()
	{
		var link = await CreateLinkAsync();
		await AddMembershipAsync(_visitorId, MembershipStatus.Active);
		await SetStatusAsAdminAsync(MembershipStatus.Rejected);
		const string emailToken = "email-token";
		await using (var context = sqlServerContainer.CreateContext())
		{
			context.PendingGroupInvites.Add(new PendingGroupInvite
			{
				GroupId = _group.Id,
				Email = "visitor@example.test",
				TokenHash = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(emailToken))),
				ExpiresAtUtc = DateTime.UtcNow.AddDays(1)
			});
			await context.SaveChangesAsync();
		}

		var service = MembershipServiceFor(_visitorId);

		(await service.AcceptPendingInviteAsync(_visitorId, emailToken)).IsT0.Should().BeTrue();
		await service.LeaveMembership(_group.Name);

		(await service.JoinWithInviteLinkAsync(link.Token)).IsT0.Should().BeTrue();
	}

	private async Task<GroupInviteLink> CreateLinkAsync() =>
		(await MembershipServiceFor(_ownerId).CreateInviteLinkAsync(_group.Id)).AsT0;

	private async Task<string> AddUserAsync()
	{
		var id = Guid.NewGuid().ToString();
		await using var context = sqlServerContainer.CreateContext();
		context.UserProfiles.Add(new UserProfile { Id = id, UserName = id });
		await context.SaveChangesAsync();
		return id;
	}

	private async Task AddMembershipAsync(string userId,
		MembershipStatus status,
		PermissionLevel permissionLevel = PermissionLevel.Write,
		OwnershipLevel ownershipLevel = OwnershipLevel.Member)
	{
		await using var context = sqlServerContainer.CreateContext();
		context.GroupMemberships.Add(new GroupMembership
		{
			GroupId = _group.Id,
			UserProfileId = userId,
			MembershipStatus = status,
			PermissionLevel = permissionLevel,
			OwnershipLevel = ownershipLevel
		});
		await context.SaveChangesAsync();
	}

	private async Task<GroupMembership?> GetMembershipAsync(string userId)
	{
		await using var context = sqlServerContainer.CreateContext();
		return await context.GroupMemberships.AsNoTracking()
			.FirstOrDefaultAsync(x => x.GroupId == _group.Id && x.UserProfileId == userId);
	}

	private async Task<GroupInviteLink> GetLinkAsync(Guid id)
	{
		await using var context = sqlServerContainer.CreateContext();
		return await context.GroupInviteLinks.AsNoTracking().SingleAsync(x => x.Id == id);
	}

	private async Task SetStatusAsAdminAsync(MembershipStatus status)
	{
		var service = new GroupService(CreateContextFactory(),
			Substitute.For<ILogger<GroupService>>(),
			Substitute.For<IDiagnosticContext>(),
			UserWithId(_ownerId),
			Substitute.For<INotificationService>(),
			Substitute.For<INotificationSettingsService>(),
			Substitute.For<IPublishEndpoint>());

		var result = await service.UpdateMembership(new GroupMembershipDto
		{
			GroupId = _group.Id,
			UserProfileId = _visitorId,
			UserDisplayName = _visitorId,
			MembershipStatus = status,
			PermissionLevel = PermissionLevel.Write,
			OwnershipLevel = OwnershipLevel.Member
		}, (await GetMembershipAsync(_visitorId))!.MembershipStatus);
		result.IsT0.Should().BeTrue();
	}

	private MembershipService MembershipServiceFor(string? userId,
		INotificationService? notificationService = null,
		IInterceptor? interceptor = null) => new(
		UserWithId(userId),
		CreateContextFactory(interceptor),
		Substitute.For<IEmailService>(),
		Substitute.For<ILogger<MembershipService>>(),
		notificationService ?? Substitute.For<INotificationService>(),
		Substitute.For<INotificationSettingsService>(),
		Options.Create(new AppOptions { BaseUrl = "https://example.test" }));

	private static CurrentUser UserWithId(string? userId) => new()
	{
		User = new ClaimsPrincipal(userId is null
			? new ClaimsIdentity()
			: new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, userId)]))
	};

	private IDbContextFactory<JordnaerDbContext> CreateContextFactory(IInterceptor? interceptor = null)
	{
		var contextFactory = Substitute.For<IDbContextFactory<JordnaerDbContext>>();
		contextFactory.CreateDbContextAsync(Arg.Any<CancellationToken>()).Returns(_ =>
			interceptor is null ? sqlServerContainer.CreateContext() : sqlServerContainer.CreateContext(interceptor));
		return contextFactory;
	}

	/// <summary>
	/// Runs <paramref name="action"/> just before the first update of <paramref name="table"/>.
	/// </summary>
	private sealed class BeforeUpdate(string table, Func<Task> action) : DbCommandInterceptor
	{
		private bool _hasRun;

		public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command,
			CommandEventData eventData,
			InterceptionResult<int> result,
			CancellationToken cancellationToken = default)
		{
			if (!_hasRun && command.CommandText.Contains("UPDATE") && command.CommandText.Contains($"[{table}]"))
			{
				_hasRun = true;
				await action();
			}

			return result;
		}
	}
}
