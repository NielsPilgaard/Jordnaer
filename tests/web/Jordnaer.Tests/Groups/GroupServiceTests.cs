using System.Security.Claims;
using Bogus;
using FluentAssertions;
using Jordnaer.Database;
using Jordnaer.Features.Authentication;
using Jordnaer.Features.Groups;
using Jordnaer.Features.Images;
using Jordnaer.Features.Notifications;
using Jordnaer.Shared;
using Jordnaer.Tests.Infrastructure;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NSubstitute;
using OneOf.Types;
using Serilog;
using Xunit;
using Claim = System.Security.Claims.Claim;
using NotFound = OneOf.Types.NotFound;

namespace Jordnaer.Tests.Groups;

[Trait("Category", "IntegrationTest")]
[Collection(nameof(SqlServerContainerCollection))]
public class GroupServiceTests : IAsyncLifetime
{
	private readonly GroupService _groupService;
	private readonly IDbContextFactory<JordnaerDbContext> _contextFactory = Substitute.For<IDbContextFactory<JordnaerDbContext>>();
	private readonly JordnaerDbContext _context;

	private readonly string _userProfileId;
	private readonly CurrentUser _currentUser;

	private readonly Faker<Group> _groupFaker = new Faker<Group>("nb_NO")
		.RuleFor(g => g.Id, _ => Guid.NewGuid())
		.RuleFor(g => g.Name, f => $"{f.Company.CompanyName()} {Guid.NewGuid():N}")
		.RuleFor(g => g.ProfilePictureUrl, f => f.Image.PicsumUrl())
		.RuleFor(g => g.ShortDescription, f => f.Lorem.Sentence())
		.RuleFor(u => u.ZipCode, f => f.Random.Int(1000, 9991))
		.RuleFor(u => u.City, f => f.Address.City())
		.RuleFor(g => g.Description, f => f.Lorem.Paragraph())
		.RuleFor(g => g.CreatedUtc, f => f.Date.Past(3));

	private readonly SqlServerContainer<JordnaerDbContext> _sqlServerContainer;

	public GroupServiceTests(SqlServerContainer<JordnaerDbContext> sqlServerContainer)
	{
		_sqlServerContainer = sqlServerContainer;

		_context = _sqlServerContainer.CreateContext();

		_userProfileId = Guid.NewGuid().ToString();

		_contextFactory.CreateDbContextAsync().ReturnsForAnyArgs(_ => sqlServerContainer.CreateContext());

		_currentUser = new CurrentUser
		{
			User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, _userProfileId)]))
		};

		_groupService = new GroupService(_contextFactory,
			Substitute.For<ILogger<GroupService>>(),
			Substitute.For<IDiagnosticContext>(),
			_currentUser,
			Substitute.For<INotificationService>(),
			Substitute.For<INotificationSettingsService>(),
			Substitute.For<IPublishEndpoint>());
	}

	[Fact]
	public async Task GetGroupForEditingAsync_ReturnsNotFound_WhenGroupDoesNotExist()
	{
		// Arrange
		var id = Guid.NewGuid();

		// Act
		var result = await _groupService.GetGroupForEditingAsync(id);

		// Assert
		result.Value.Should().BeOfType<NotFound>();
	}

	[Fact]
	public async Task GetGroupForEditingAsync_ReturnsGroupDto_WhenGroupExists()
	{
		// Arrange
		AddUserProfile();
		var group = AddGroup();
		await _context.SaveChangesAsync();

		// Act
		var groupDto = await _groupService.GetGroupForEditingAsync(group.Id);

		// Assert
		groupDto.Value.Should().BeOfType<Group>();
		group = groupDto.AsT0;
		group.Should().NotBeNull();
		group.Name.Should().Be(group.Name);
		group.Description.Should().Be(group.Description);
		group.ShortDescription.Should().Be(group.ShortDescription);
		group.City.Should().Be(group.City);
		group.ZipCode.Should().Be(group.ZipCode);
	}

	[Fact]
	public async Task CreateGroupAsync_ReturnsNoContent_WhenGroupIsCreated()
	{
		// Arrange
		AddUserProfile();
		await _context.SaveChangesAsync();
		var group = new Group
		{
			Id = Guid.NewGuid(),
			Name = "Test Group",
			Description = "Test Group Description",
			ShortDescription = "Test Group Short Description",
			City = "Test City",
			ZipCode = 1234
		};

		// Act
		var result = await _groupService.CreateGroupAsync(group);

		// Assert
		result.Value.Should().BeOfType<Success>();
	}

	[Fact]
	public async Task CreateGroupAsync_TrimsName()
	{
		// Arrange
		AddUserProfile();
		await _context.SaveChangesAsync();
		var name = $"Group {Guid.NewGuid():N}";
		var group = new Group { Id = Guid.NewGuid(), Name = $" {name} ", ShortDescription = "Test" };

		// Act
		await _groupService.CreateGroupAsync(group);

		// Assert
		var savedName = await _context.Groups.Where(x => x.Id == group.Id).Select(x => x.Name).SingleAsync();
		savedName.Should().Be(name);
	}

	[Fact]
	public async Task CreateGroupAsync_KeepsTheCategoryName_WhenTheSubmittedNameIsOutdated()
	{
		// Arrange
		AddUserProfile();
		var category = new Jordnaer.Shared.Category { Name = $"Category {Guid.NewGuid():N}" };
		_context.Categories.Add(category);
		await _context.SaveChangesAsync();
		var group = new Group
		{
			Id = Guid.NewGuid(),
			Name = $"Group {Guid.NewGuid():N}",
			ShortDescription = "Test",
			Categories = [new Jordnaer.Shared.Category { Id = category.Id, Name = "Outdated name" }]
		};

		// Act
		await _groupService.CreateGroupAsync(group);

		// Assert
		var savedNames = await _context.Groups.AsNoTracking().Where(x => x.Id == group.Id)
			.SelectMany(x => x.Categories.Select(c => c.Name)).ToListAsync();
		savedNames.Should().Equal(category.Name);
	}

	[Fact]
	public async Task UpdateGroupAsync_TrimsName_SavedWithTrailingSpace()
	{
		// Arrange
		AddUserProfile();
		var group = AddGroup();
		await _context.SaveChangesAsync();
		var untrimmed = $"Group {Guid.NewGuid():N} ";
		await _context.Groups.Where(x => x.Id == group.Id)
			.ExecuteUpdateAsync(x => x.SetProperty(g => g.Name, untrimmed));

		// Act
		var loaded = await _context.Groups.AsNoTracking().Include(x => x.Categories).SingleAsync(x => x.Id == group.Id);
		loaded.Name = loaded.Name;
		await _groupService.UpdateGroupAsync(loaded);

		// Assert
		var savedName = await _context.Groups.Where(x => x.Id == group.Id).Select(x => x.Name).SingleAsync();
		savedName.Should().Be(untrimmed.TrimEnd());
	}

	[Fact]
	public async Task CreateGroupAsync_ReturnsBadRequest_WhenGroupUsesNonUniqueName()
	{
		// Arrange
		AddUserProfile();
		var existingGroup = AddGroup();
		await _context.SaveChangesAsync();

		var group = new Group
		{
			Id = Guid.NewGuid(),
			Name = existingGroup.Name,
			Description = "Test Group Description",
			ShortDescription = "Test Group Short Description",
			City = "Test City",
			ZipCode = 1234
		};

		// Act
		var result = await _groupService.CreateGroupAsync(group);

		// Assert
		result.Value.Should().BeOfType<Error<string>>();
	}

	[Fact]
	public async Task UpdateGroupAsync_ReturnsNotFound_WhenGroupDoesNotExist()
	{
		// Arrange
		var group = new Group
		{
			Id = NewId.NextGuid(),
			Name = "Test Group",
			Description = "Test Group Description",
			ShortDescription = "Test Group Short Description",
			City = "Test City",
			ZipCode = 1234
		};

		// Act
		var result = await _groupService.UpdateGroupAsync(group);

		// Assert
		result.Value.Should().BeOfType<Error<string>>();
	}

	[Fact]
	public async Task UpdateGroupAsync_ReturnsNoContent_WhenGroupIsUpdated()
	{
		// Arrange
		AddUserProfile();
		var group = AddGroup();
		await _context.SaveChangesAsync();
		_context.Entry(group).State = EntityState.Detached;

		var updatedGroup = new Group
		{
			Id = group.Id,
			Name = "Updated Test Group",
			Description = "Updated Test Group Description",
			ShortDescription = "Updated Test Group Short Description",
			City = "Updated Test City",
			ZipCode = 4321
		};

		// Act
		var result = await _groupService.UpdateGroupAsync(updatedGroup);

		// Assert
		result.Value.Should().BeOfType<Success>();
	}

	public static TheoryData<MembershipStatus?, PermissionLevel, OwnershipLevel> PeopleWhoDoNotRunTheGroup => new()
	{
		{ null, default, default },
		{ MembershipStatus.Active, PermissionLevel.None, OwnershipLevel.Member },
		{ MembershipStatus.Active, PermissionLevel.Write, OwnershipLevel.Member },
		// Former administrators keep their permission level
		{ MembershipStatus.Left, PermissionLevel.Admin, OwnershipLevel.Owner },
		{ MembershipStatus.Rejected, PermissionLevel.Admin, OwnershipLevel.Member },
		{ MembershipStatus.PendingApprovalFromGroup, PermissionLevel.Admin, OwnershipLevel.Member },
		{ MembershipStatus.PendingApprovalFromUser, PermissionLevel.Admin, OwnershipLevel.Member }
	};

	[Theory]
	[MemberData(nameof(PeopleWhoDoNotRunTheGroup))]
	public async Task OnlyAdministrators_CanOpenOrChangeAGroup(MembershipStatus? status, PermissionLevel permission, OwnershipLevel ownership)
	{
		// Arrange
		var group = await AddGroupOfSomeoneElseAsync(status, permission, ownership);
		var imageService = Substitute.For<IImageService>();

		// Act
		var opened = await _groupService.GetGroupForEditingAsync(group.Id);
		var updated = await _groupService.UpdateGroupAsync(new Group { Id = group.Id, Name = "Changed", ShortDescription = "Changed" });
		var deleted = await _groupService.DeleteGroupAsync(group.Id);
		var changePicture = () => CreateProfileImageService(imageService).SetGroupProfilePictureAsync(new SetGroupProfilePicture(group, [1]));

		// Assert
		opened.Value.Should().BeOfType<NotFound>();
		updated.Value.Should().BeOfType<Error<string>>();
		deleted.Value.Should().BeOfType<Error>();
		await changePicture.Should().ThrowAsync<UnauthorizedAccessException>();
		imageService.ReceivedCalls().Should().BeEmpty();

		await using var context = _sqlServerContainer.CreateContext();
		var saved = await context.Groups.AsNoTracking().SingleAsync(x => x.Id == group.Id);
		saved.Should().BeEquivalentTo(new { group.Name, group.ShortDescription, group.ProfilePictureUrl });
	}

	[Theory]
	[InlineData(PermissionLevel.Admin, OwnershipLevel.Member)]
	[InlineData(PermissionLevel.Write, OwnershipLevel.Owner)]
	public async Task Administrators_CanOpenAndChangeAGroup(PermissionLevel permission, OwnershipLevel ownership)
	{
		// Arrange
		var group = await AddGroupOfSomeoneElseAsync(MembershipStatus.Active, permission, ownership);
		var imageService = Substitute.For<IImageService>();
		imageService.UploadImageAsync(default!, default!, default(byte[])!).ReturnsForAnyArgs("https://example.com/new.webp");

		// Act
		var opened = await _groupService.GetGroupForEditingAsync(group.Id);
		var updated = await _groupService.UpdateGroupAsync(new Group { Id = group.Id, Name = $"Changed {group.Id}", ShortDescription = "Changed" });
		await CreateProfileImageService(imageService).SetGroupProfilePictureAsync(new SetGroupProfilePicture(group, [1]));

		// Assert
		opened.Value.Should().BeOfType<Group>();
		updated.Value.Should().BeOfType<Success>();

		await using var context = _sqlServerContainer.CreateContext();
		var saved = await context.Groups.AsNoTracking().SingleAsync(x => x.Id == group.Id);
		saved.Should().BeEquivalentTo(new { ShortDescription = "Changed", ProfilePictureUrl = "https://example.com/new.webp" });
	}

	[Fact]
	public async Task SetGroupProfilePictureAsync_Works_BeforeTheGroupIsCreated()
	{
		// Arrange
		var imageService = Substitute.For<IImageService>();
		imageService.UploadImageAsync(default!, default!, default(byte[])!).ReturnsForAnyArgs("https://example.com/new.webp");

		// Act
		var url = await CreateProfileImageService(imageService)
			.SetGroupProfilePictureAsync(new SetGroupProfilePicture(_groupFaker.Generate(), [1]));

		// Assert
		url.Should().Be("https://example.com/new.webp");
	}

	[Fact]
	public async Task DeleteGroupAsync_ReturnsError_WhenTheUserOnlyOwnsAnotherGroup()
	{
		// Arrange
		var group = await AddGroupOfSomeoneElseAsync(null, default, default);
		AddGroup();
		await _context.SaveChangesAsync();

		// Act
		var result = await _groupService.DeleteGroupAsync(group.Id);

		// Assert
		result.Value.Should().BeOfType<Error>();
		(await _context.Groups.AsNoTracking().AnyAsync(x => x.Id == group.Id)).Should().BeTrue();
	}

	[Fact]
	public async Task DeleteGroupAsync_ReturnsNotFound_WhenGroupDoesNotExist()
	{
		// Arrange
		var id = Guid.NewGuid();

		// Act
		var result = await _groupService.DeleteGroupAsync(id);

		// Assert
		result.Value.Should().BeOfType<NotFound>();
	}

	[Fact]
	public async Task DeleteGroupAsync_ReturnsUnauthorized_WhenGroupHasNoOwner()
	{
		// Arrange
		var group = new Group
		{
			Id = Guid.NewGuid(),
			Name = "Test Group",
			Description = "Test Group Description",
			ShortDescription = "Test Group Short Description",
			City = "Test City",
			ZipCode = 1234
		};

		_context.Groups.Add(group);
		await _context.SaveChangesAsync();

		// Act
		var result = await _groupService.DeleteGroupAsync(group.Id);

		// Assert
		result.Value.Should().BeOfType<Error>();
	}

	[Fact]
	public async Task DeleteGroupAsync_ReturnsUnauthorized_WhenRequestIsNotFromOwner()
	{
		// Arrange
		var userId = Guid.NewGuid().ToString();
		AddUserProfile(userId);
		var group = AddGroup(userId);
		await _context.SaveChangesAsync();

		// Act
		var result = await _groupService.DeleteGroupAsync(group.Id);

		// Assert
		result.Value.Should().BeOfType<Error>();
	}

	[Fact]
	public async Task DeleteGroupAsync_ReturnsNoContent_WhenGroupIsDeleted()
	{
		// Arrange
		AddUserProfile();
		var group = AddGroup();
		await _context.SaveChangesAsync();

		// Act
		var result = await _groupService.DeleteGroupAsync(group.Id);

		// Assert
		result.Value.Should().BeOfType<Success>();
	}

	[Fact]
	public async Task GetSharedGroupsAsync_ReturnsOnlyGroupsWhereBothAreActiveMembers()
	{
		// Arrange
		var otherUserId = Guid.NewGuid().ToString();
		AddUserProfile();
		AddUserProfile(otherUserId);

		var shared = AddGroup();
		AddMembership(shared, otherUserId, MembershipStatus.Active);

		AddGroup();
		AddGroup(otherUserId);
		foreach (var status in Enum.GetValues<MembershipStatus>().Except([MembershipStatus.Active]))
		{
			AddMembership(AddGroup(), otherUserId, status);
			AddMembership(AddGroup(otherUserId), _userProfileId, status);
		}

		await _context.SaveChangesAsync();

		// Act
		var groups = await _groupService.GetSharedGroupsAsync(otherUserId);

		// Assert
		groups.Should().ContainSingle().Which.Should().BeEquivalentTo(new { shared.Id, shared.Name, MemberCount = 2 });
	}

	[Fact]
	public async Task GetSharedGroupsAsync_ReturnsNothing_ForYourOwnProfile()
	{
		// Arrange
		AddUserProfile();
		AddGroup();
		await _context.SaveChangesAsync();

		// Act
		var groups = await _groupService.GetSharedGroupsAsync(_userProfileId);

		// Assert
		groups.Should().BeEmpty();
	}

	[Fact]
	public async Task GetPendingMembershipCountsForUserAsync_OnlyCountsGroups_WhereTheAdminIsAnActiveMember()
	{
		// Arrange
		var applicantId = Guid.NewGuid().ToString();
		AddUserProfile();
		AddUserProfile(applicantId);
		var current = AddGroup();
		var former = AddGroup();
		// Invited again after leaving
		former.Memberships.Single().MembershipStatus = MembershipStatus.PendingApprovalFromUser;
		AddMembership(current, applicantId, MembershipStatus.PendingApprovalFromGroup);
		AddMembership(former, applicantId, MembershipStatus.PendingApprovalFromGroup);
		await _context.SaveChangesAsync();

		// Act
		var counts = await _groupService.GetPendingMembershipCountsForUserAsync();

		// Assert
		counts.Should().Equal(new Dictionary<Guid, int> { [current.Id] = 1 });
	}

	private ProfileImageService CreateProfileImageService(IImageService imageService) =>
		new(_contextFactory, imageService, _currentUser);

	/// <summary>
	/// Adds a group owned by another user. The current user has no membership if <paramref name="status"/> is null.
	/// </summary>
	private async Task<Group> AddGroupOfSomeoneElseAsync(MembershipStatus? status, PermissionLevel permission, OwnershipLevel ownership)
	{
		var ownerId = Guid.NewGuid().ToString();
		AddUserProfile();
		AddUserProfile(ownerId);
		var group = AddGroup(ownerId);
		if (status is not null)
		{
			group.Memberships.Add(new GroupMembership
			{
				GroupId = group.Id,
				UserProfileId = _userProfileId,
				MembershipStatus = status.Value,
				PermissionLevel = permission,
				OwnershipLevel = ownership
			});
		}

		await _context.SaveChangesAsync();

		return group;
	}

	private static void AddMembership(Group group, string userId, MembershipStatus status) =>
		group.Memberships.Add(new GroupMembership
		{
			GroupId = group.Id,
			UserProfileId = userId,
			MembershipStatus = status
		});

	public Group AddGroup(string? userId = null)
	{
		var groupId = Guid.NewGuid();
		userId ??= _userProfileId;

		var group = _groupFaker.Generate();
		group.Memberships =
		[
			new GroupMembership
			{
				GroupId = groupId,
				UserProfileId = userId,
				OwnershipLevel = OwnershipLevel.Owner,
				MembershipStatus = MembershipStatus.Active,
				PermissionLevel = PermissionLevel.Admin
			}
		];
		_context.Groups.Add(group);

		return group;
	}

	private void AddUserProfile(string? userId = null) =>
		_context.UserProfiles.Add(new UserProfile { Id = userId ?? _userProfileId });

	public Task InitializeAsync() => Task.CompletedTask;

	public async Task DisposeAsync()
	{
		await using var context = _sqlServerContainer.CreateContext();
		await context.Groups.ExecuteDeleteAsync();
		await _context.DisposeAsync();
	}
}
