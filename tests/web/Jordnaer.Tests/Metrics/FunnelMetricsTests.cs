using System.Diagnostics.Metrics;
using System.Security.Claims;
using FluentAssertions;
using Jordnaer.Database;
using Jordnaer.Features.Authentication;
using Jordnaer.Features.Groups;
using Jordnaer.Features.Metrics;
using Jordnaer.Features.Notifications;
using Jordnaer.Features.Profile;
using Jordnaer.Shared;
using Jordnaer.Tests.Infrastructure;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NetTopologySuite.Geometries;
using NSubstitute;
using Serilog;
using Xunit;
using Claim = System.Security.Claims.Claim;

namespace Jordnaer.Tests.Metrics;

[Trait("Category", "IntegrationTest")]
[Collection(nameof(SqlServerContainerCollection))]
public class FunnelMetricsTests(SqlServerContainer<JordnaerDbContext> sqlServerContainer)
{
	private readonly CurrentUser _currentUser = new()
	{
		User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString())]))
	};

	[Fact]
	public async Task UpdateUserProfile_CountsCompletion_OnlyTheFirstTime()
	{
		var userId = _currentUser.Id!;
		await using (var context = sqlServerContainer.CreateContext())
		{
			context.UserProfiles.Add(new UserProfile { Id = userId, UserName = userId });
			await context.SaveChangesAsync();
		}

		var service = new ProfileService(CreateContextFactory(),
			_currentUser,
			Substitute.For<ILogger<ProfileService>>(),
			Substitute.For<IProfileCache>(),
			Substitute.For<IPublishEndpoint>());
		var profile = new UserProfile { Id = userId, UserName = userId, FirstName = "Ada", LastName = "Holm" };
		using var counter = new CountingListener(JordnaerMetrics.ProfilesCompletedCounter);

		await service.UpdateUserProfile(profile);
		counter.Total.Should().Be(0, "the location is missing");

		profile.ZipCode = 8000;
		profile.Location = new Point(10.2, 56.15) { SRID = 4326 };
		await service.UpdateUserProfile(profile);
		await service.UpdateUserProfile(profile);

		counter.Total.Should().Be(1);
	}

	[Theory]
	[InlineData(MembershipStatus.PendingApprovalFromGroup, 1)]
	[InlineData(MembershipStatus.Rejected, 1)]
	[InlineData(MembershipStatus.Active, 0)]
	public async Task UpdateMembership_CountsJoin_WhenMemberBecomesActive(MembershipStatus previousStatus, int expected)
	{
		var group = new Group { Id = Guid.NewGuid(), Name = $"{Guid.NewGuid()}", ShortDescription = "Vi leger sammen" };
		var memberId = Guid.NewGuid().ToString();
		await using (var context = sqlServerContainer.CreateContext())
		{
			context.Groups.Add(group);
			context.UserProfiles.AddRange(
				new UserProfile { Id = _currentUser.Id!, UserName = _currentUser.Id },
				new UserProfile { Id = memberId, UserName = memberId });
			context.GroupMemberships.AddRange(
				new GroupMembership
				{
					GroupId = group.Id,
					UserProfileId = _currentUser.Id!,
					MembershipStatus = MembershipStatus.Active,
					OwnershipLevel = OwnershipLevel.Owner,
					PermissionLevel = PermissionLevel.Admin
				},
				new GroupMembership { GroupId = group.Id, UserProfileId = memberId, MembershipStatus = previousStatus });
			await context.SaveChangesAsync();
		}

		var service = new GroupService(CreateContextFactory(),
			Substitute.For<ILogger<GroupService>>(),
			Substitute.For<IDiagnosticContext>(),
			_currentUser,
			Substitute.For<INotificationService>(),
			Substitute.For<INotificationSettingsService>(),
			Substitute.For<IPublishEndpoint>());
		using var counter = new CountingListener(JordnaerMetrics.GroupJoinsCounter);

		var result = await service.UpdateMembership(new GroupMembershipDto
		{
			GroupId = group.Id,
			UserProfileId = memberId,
			UserDisplayName = memberId,
			MembershipStatus = MembershipStatus.Active,
			PermissionLevel = PermissionLevel.None,
			OwnershipLevel = OwnershipLevel.None
		});

		result.IsT0.Should().BeTrue();
		counter.Total.Should().Be(expected);
	}

	private IDbContextFactory<JordnaerDbContext> CreateContextFactory()
	{
		var contextFactory = Substitute.For<IDbContextFactory<JordnaerDbContext>>();
		contextFactory.CreateDbContextAsync(Arg.Any<CancellationToken>()).Returns(_ => sqlServerContainer.CreateContext());
		return contextFactory;
	}

	private sealed class CountingListener : IDisposable
	{
		private readonly MeterListener _listener = new();
		private int _total;

		public CountingListener(Instrument instrument)
		{
			_listener.SetMeasurementEventCallback<int>((_, measurement, _, _) => Interlocked.Add(ref _total, measurement));
			_listener.EnableMeasurementEvents(instrument);
			_listener.Start();
		}

		public int Total => _total;

		public void Dispose() => _listener.Dispose();
	}
}
