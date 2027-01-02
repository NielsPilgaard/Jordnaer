using System.Security.Claims;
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
using Serilog;
using Xunit;
using Claim = System.Security.Claims.Claim;

namespace Jordnaer.Tests.Groups;

/// <summary>
/// A group with an owner and an administrator, and a person who isn't in it.
/// </summary>
public abstract class GroupTestBase(SqlServerContainer<JordnaerDbContext> sqlServerContainer) : IAsyncLifetime
{
	protected readonly SqlServerContainer<JordnaerDbContext> _sqlServerContainer = sqlServerContainer;
	protected readonly Group _group = new() { Id = Guid.NewGuid(), Name = $"{Guid.NewGuid()}", ShortDescription = "Vi leger sammen" };
	protected readonly IHubContext<NotificationHub, INotificationHub> _hubContext = Substitute.For<IHubContext<NotificationHub, INotificationHub>>();
	protected string _ownerId = "";
	protected string _adminId = "";
	protected string _applicantId = "";

	public virtual async Task InitializeAsync()
	{
		await using (var context = _sqlServerContainer.CreateContext())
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

	public virtual async Task DisposeAsync()
	{
		// Other tests in the collection count every notification in the database
		await using var context = _sqlServerContainer.CreateContext();
		await context.Notifications.Where(x => x.SourceId!.StartsWith(_group.Id.ToString())).ExecuteDeleteAsync();
	}

	protected async Task<string> AddUserAsync()
	{
		var id = Guid.NewGuid().ToString();
		await using var context = _sqlServerContainer.CreateContext();
		context.UserProfiles.Add(new UserProfile { Id = id, UserName = id });
		await context.SaveChangesAsync();
		return id;
	}

	protected async Task AddMembershipAsync(string userId,
		MembershipStatus status,
		PermissionLevel permissionLevel = PermissionLevel.Write,
		OwnershipLevel ownershipLevel = OwnershipLevel.Member)
	{
		await using var context = _sqlServerContainer.CreateContext();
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

	protected async Task<GroupMembership> GetMembershipAsync(string userId)
	{
		await using var context = _sqlServerContainer.CreateContext();
		return await context.GroupMemberships.AsNoTracking().SingleAsync(x => x.GroupId == _group.Id && x.UserProfileId == userId);
	}

	protected GroupService GroupServiceFor(string userId, IInterceptor? interceptor = null) => new(
		CreateContextFactory(interceptor),
		Substitute.For<ILogger<GroupService>>(),
		Substitute.For<IDiagnosticContext>(),
		UserWithId(userId),
		CreateNotificationService(),
		CreateNotificationSettings(),
		Substitute.For<IPublishEndpoint>());

	protected MembershipService MembershipServiceFor(string userId) => new(
		UserWithId(userId),
		CreateContextFactory(),
		Substitute.For<IEmailService>(),
		Substitute.For<ILogger<MembershipService>>(),
		CreateNotificationService(),
		CreateNotificationSettings(),
		Options.Create(new AppOptions { BaseUrl = "https://example.test" }));

	protected NotificationService CreateNotificationService() => new(
		CreateContextFactory(),
		_hubContext,
		Substitute.For<IPublishEndpoint>(),
		Options.Create(new AppOptions { BaseUrl = "https://example.test" }),
		Substitute.For<ILogger<NotificationService>>());

	protected static INotificationSettingsService CreateNotificationSettings()
	{
		var settings = Substitute.For<INotificationSettingsService>();
		settings.GetGroupMembershipPreferencesAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(new GroupNotificationPreferences());
		settings.GetGroupMembershipPreferencesAsync(Arg.Any<IEnumerable<string>>(), Arg.Any<CancellationToken>())
			.Returns([]);
		return settings;
	}

	protected static CurrentUser UserWithId(string userId) => new()
	{
		User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, userId)]))
	};

	protected IDbContextFactory<JordnaerDbContext> CreateContextFactory(IInterceptor? interceptor = null)
	{
		var contextFactory = Substitute.For<IDbContextFactory<JordnaerDbContext>>();
		contextFactory.CreateDbContextAsync(Arg.Any<CancellationToken>()).Returns(_ =>
			interceptor is null ? _sqlServerContainer.CreateContext() : _sqlServerContainer.CreateContext(interceptor));
		return contextFactory;
	}

	/// <summary>
	/// Starts <paramref name="action"/> just before the first save. Doesn't wait for it to finish,
	/// because it may be waiting for the save.
	/// </summary>
	protected sealed class DuringFirstSave(Func<Task> action) : SaveChangesInterceptor
	{
		public Task Started { get; private set; } = Task.CompletedTask;
		private bool _isDone;

		public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
			InterceptionResult<int> result,
			CancellationToken cancellationToken = default)
		{
			if (!_isDone)
			{
				_isDone = true;
				Started = action();
				await Task.WhenAny(Started, Task.Delay(TimeSpan.FromSeconds(1), cancellationToken));
			}

			return result;
		}
	}
}
