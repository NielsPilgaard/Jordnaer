using System.Security.Claims;
using FluentAssertions;
using Jordnaer.Database;
using Jordnaer.Extensions;
using Jordnaer.Features.Authentication;
using Jordnaer.Features.Email;
using Jordnaer.Features.Groups;
using Jordnaer.Features.Membership;
using Jordnaer.Features.Notifications;
using Jordnaer.Shared;
using Jordnaer.Tests.Infrastructure;
using MassTransit;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using OneOf;
using OneOf.Types;
using Serilog;
using Xunit;
using Claim = System.Security.Claims.Claim;

namespace Jordnaer.Tests.Groups;

[Trait("Category", "IntegrationTest")]
[Collection(nameof(SqlServerContainerCollection))]
public class GroupRequestTests(SqlServerContainer<JordnaerDbContext> sqlServerContainer) : IAsyncLifetime
{
	private readonly Group _group = new() { Id = Guid.NewGuid(), Name = $"{Guid.NewGuid()}", ShortDescription = "Vi leger sammen" };
	private readonly IHubContext<NotificationHub, INotificationHub> _hubContext = Substitute.For<IHubContext<NotificationHub, INotificationHub>>();
	private string _ownerId = "";
	private string _adminId = "";
	private string _applicantId = "";

	public async Task InitializeAsync()
	{
		await using (var context = sqlServerContainer.CreateContext())
		{
			context.Groups.Add(_group);
			await context.SaveChangesAsync();
		}

		_ownerId = await AddUserAsync();
		_adminId = await AddUserAsync();
		_applicantId = await AddUserAsync();
		await AddMembershipAsync(_ownerId, MembershipStatus.Active, PermissionLevel.Admin, OwnershipLevel.Owner);
		await AddMembershipAsync(_adminId, MembershipStatus.Active, PermissionLevel.Admin);
	}

	public async Task DisposeAsync()
	{
		// Other tests in the collection count every notification in the database
		await using var context = sqlServerContainer.CreateContext();
		await context.Notifications.Where(x => x.SourceId!.StartsWith(_group.Id.ToString())).ExecuteDeleteAsync();
	}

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
		var interceptor = new BeforeSave(() => AnswerAsync(_ownerId, MembershipStatus.Active));

		var result = await AnswerAsync(_adminId, MembershipStatus.Rejected, interceptor);

		result.AsT1.Value.Should().Be("Anmodningen er allerede besvaret eller trukket tilbage.");
		(await GetMembershipAsync(_applicantId)).MembershipStatus.Should().Be(MembershipStatus.Active);
		(await GetNotificationsAsync(NotificationType.GroupMembershipRejected)).Should().BeEmpty();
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

	private async Task<GroupMembership> GetMembershipAsync(string userId)
	{
		await using var context = sqlServerContainer.CreateContext();
		return await context.GroupMemberships.AsNoTracking().SingleAsync(x => x.GroupId == _group.Id && x.UserProfileId == userId);
	}

	private async Task<List<Notification>> GetNotificationsAsync(NotificationType type)
	{
		await using var context = sqlServerContainer.CreateContext();
		return await context.Notifications.AsNoTracking()
			.Where(x => x.Type == type && x.SourceId!.StartsWith(_group.Id.ToString()))
			.ToListAsync();
	}

	private GroupService GroupServiceFor(string userId, IInterceptor? interceptor = null) => new(
		CreateContextFactory(interceptor),
		Substitute.For<ILogger<GroupService>>(),
		Substitute.For<IDiagnosticContext>(),
		UserWithId(userId),
		CreateNotificationService(),
		CreateNotificationSettings(),
		Substitute.For<IPublishEndpoint>());

	private MembershipService MembershipServiceFor(string userId) => new(
		UserWithId(userId),
		CreateContextFactory(),
		Substitute.For<IEmailService>(),
		Substitute.For<ILogger<MembershipService>>(),
		CreateNotificationService(),
		CreateNotificationSettings(),
		Options.Create(new AppOptions { BaseUrl = "https://example.test" }));

	private NotificationService CreateNotificationService() => new(
		CreateContextFactory(),
		_hubContext,
		Substitute.For<IPublishEndpoint>(),
		Options.Create(new AppOptions { BaseUrl = "https://example.test" }),
		Substitute.For<ILogger<NotificationService>>());

	private static INotificationSettingsService CreateNotificationSettings()
	{
		var settings = Substitute.For<INotificationSettingsService>();
		settings.GetGroupMembershipPreferencesAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(new GroupNotificationPreferences());
		settings.GetGroupMembershipPreferencesAsync(Arg.Any<IEnumerable<string>>(), Arg.Any<CancellationToken>())
			.Returns([]);
		return settings;
	}

	private static CurrentUser UserWithId(string userId) => new()
	{
		User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, userId)]))
	};

	private IDbContextFactory<JordnaerDbContext> CreateContextFactory(IInterceptor? interceptor = null)
	{
		var contextFactory = Substitute.For<IDbContextFactory<JordnaerDbContext>>();
		contextFactory.CreateDbContextAsync(Arg.Any<CancellationToken>()).Returns(_ =>
			interceptor is null ? sqlServerContainer.CreateContext() : sqlServerContainer.CreateContext(interceptor));
		return contextFactory;
	}

	/// <summary>
	/// Runs <paramref name="action"/> between reading the membership and saving it.
	/// </summary>
	private sealed class BeforeSave(Func<Task> action) : SaveChangesInterceptor
	{
		public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
			InterceptionResult<int> result,
			CancellationToken cancellationToken = default)
		{
			await action();
			return result;
		}
	}
}
