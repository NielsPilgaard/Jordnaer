using Bogus;
using FluentAssertions;
using Jordnaer.Database;
using Jordnaer.Features.Profile;
using Jordnaer.Features.UserSearch;
using Jordnaer.Shared;
using Jordnaer.Tests.Infrastructure;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Xunit;

namespace Jordnaer.Tests.UserSearch;

[Trait("Category", "IntegrationTest")]
[Collection(nameof(SqlServerContainerCollection))]
public class UserSearchServiceTests
{
	private readonly IDbContextFactory<JordnaerDbContext> _contextFactory = Substitute.For<IDbContextFactory<JordnaerDbContext>>();
	private readonly ILocationService _locationServiceMock = Substitute.For<ILocationService>();
	private readonly UserSearchService _sut;
	private readonly Faker _faker = new();
	private readonly JordnaerDbContext _context;

	public UserSearchServiceTests(SqlServerContainer<JordnaerDbContext> sqlServerContainer)
	{
		_context = sqlServerContainer.CreateContext();
		_contextFactory.CreateDbContextAsync().ReturnsForAnyArgs(_context);

		_sut = new UserSearchService(_locationServiceMock, _contextFactory);
	}

	[Fact]
	public async Task Return_UserSearchResult_Given_Valid_Filter()
	{
		// Arrange
		var filter = new UserSearchFilter();

		// Act
		await _context.UserProfiles.ExecuteDeleteAsync();
		var result = await _sut.GetUsersAsync(filter);

		// Assert
		result.TotalCount.Should().Be(0);
		result.Users.Should().BeEquivalentTo(new List<UserDto>());
	}

	[Fact]
	public async Task Return_UserSearchResult_With_Category_Filter()
	{
		// Arrange
		var filter = new UserSearchFilter { Categories = [_faker.Lorem.Word()] };
		var users = CreateTestUsers(5);
		// Ensure at least one user is looking for the specified activity
		users[0].Categories.Add(new Shared.Category { Name = filter.Categories.First() });
		_context.UserProfiles.AddRange(users);
		await _context.SaveChangesAsync();

		// Act
		var result = await _sut.GetUsersAsync(filter);

		// Assert
		result.TotalCount.Should().BeGreaterThanOrEqualTo(1);
		result.Users.Should().ContainSingle(u => u.Categories.Contains(filter.Categories.First()));
	}

	[Fact]
	public async Task Return_UserSearchResult_With_FirstName_Filter()
	{
		// Arrange
		var firstName = _faker.Name.FirstName();
		var filter = new UserSearchFilter { Name = firstName };
		var users = CreateTestUsers(5);
		// Ensure at least one user has the specified name in their SearchableName
		users[0].FirstName = firstName;
		users[0].SearchableName = $"{firstName}{users[0].LastName}{users[0].UserName}";
		await _context.UserProfiles.ExecuteDeleteAsync();
		_context.UserProfiles.AddRange(users);
		await _context.SaveChangesAsync();

		// Act
		var result = await _sut.GetUsersAsync(filter);

		// Assert
		result.TotalCount.Should().Be(1);
		result.Users.Should().ContainSingle(user => user.FirstName == firstName);
	}

	[Fact]
	public async Task Return_UserSearchResult_With_LastName_Filter()
	{
		// Arrange
		// Use a unique last name to prevent collisions with randomly generated names
		var lastName = $"UniqueSurname{Guid.NewGuid():N}";
		var filter = new UserSearchFilter { Name = lastName };
		var users = CreateTestUsers(5);
		// Ensure at least one user has the specified name in their SearchableName
		users[0].LastName = lastName;
		users[0].SearchableName = $"{users[0].FirstName}{lastName}{users[0].UserName}";
		await _context.UserProfiles.ExecuteDeleteAsync();
		_context.UserProfiles.AddRange(users);
		await _context.SaveChangesAsync();

		// Act
		var result = await _sut.GetUsersAsync(filter);

		// Assert
		result.TotalCount.Should().Be(1);
		result.Users.Should().ContainSingle(user => user.LastName == lastName);
	}

	[Fact]
	public async Task Return_UserSearchResult_With_ProfileName_Filter()
	{
		// Arrange
		var userName = _faker.Internet.UserName();
		var filter = new UserSearchFilter { Name = userName };
		var users = CreateTestUsers(5);
		// Ensure at least one user has the specified name in their SearchableName
		users[0].UserName = userName;
		users[0].SearchableName = $"{users[0].FirstName}{users[0].LastName}{userName}";
		await _context.UserProfiles.ExecuteDeleteAsync();
		_context.UserProfiles.AddRange(users);
		await _context.SaveChangesAsync();

		// Act
		var result = await _sut.GetUsersAsync(filter);

		// Assert
		result.TotalCount.Should().Be(1);
		result.Users.Should().ContainSingle(user => user.UserName == userName);
	}

	[Fact]
	public async Task Return_UserSearchResult_With_CombinedName_Filter()
	{
		// Arrange
		var firstName = _faker.Name.FirstName();
		var lastName = _faker.Name.LastName();

		var filter = new UserSearchFilter { Name = $"{firstName} {lastName}" };
		var users = CreateTestUsers(5);
		// Ensure at least one user has the specified name in their SearchableName
		users[0].FirstName = firstName;
		users[0].LastName = lastName;
		users[0].SearchableName = $"{firstName}{lastName}{users[0].UserName}";
		await _context.UserProfiles.ExecuteDeleteAsync();
		_context.UserProfiles.AddRange(users);
		await _context.SaveChangesAsync();

		// Act
		var result = await _sut.GetUsersAsync(filter);

		// Assert
		result.TotalCount.Should().Be(1);
		result.Users.Should().ContainSingle(user => user.FirstName == firstName &&
													user.LastName == lastName);
	}

	[Fact]
	public async Task Return_UserSearchResult_With_ChildGender_Filter()
	{
		// Arrange
		var filter = new UserSearchFilter { ChildGender = _faker.PickRandom<Gender>() };
		var users = CreateTestUsers(5);

		// Ensure at least one user has a child with the specified gender
		users[0].ChildProfiles.Add(new ChildProfile
		{
			Gender = filter.ChildGender.Value,
			FirstName = _faker.Name.FirstName()
		});
		await _context.UserProfiles.ExecuteDeleteAsync();
		_context.UserProfiles.AddRange(users);
		await _context.SaveChangesAsync();

		// Act
		var result = await _sut.GetUsersAsync(filter);

		// Assert
		result.TotalCount.Should().Be(1);
		result.Users.Should().ContainSingle(u => u.Children.Any(c => c.Gender == filter.ChildGender));
	}

	[Fact]
	public async Task Return_UserSearchResult_With_MinimumChildAge_Filter()
	{
		// Arrange
		var filter = new UserSearchFilter { MinimumChildAge = _faker.Random.Number(1, 10) };
		var users = CreateTestUsers(5);
		// Ensure at least one user has a child with the specified minimum age
		users[0].ChildProfiles.Add(new ChildProfile
		{
			DateOfBirth = DateTime.UtcNow.AddYears(-filter.MinimumChildAge.Value),
			FirstName = _faker.Name.FirstName()
		});
		await _context.UserProfiles.ExecuteDeleteAsync();
		_context.UserProfiles.AddRange(users);
		await _context.SaveChangesAsync();

		// Act
		var result = await _sut.GetUsersAsync(filter);

		// Assert
		result.TotalCount.Should().Be(1);
		result.Users.Should()
			.ContainSingle(user => user.Children.Any(child =>
				child.Age >= filter.MinimumChildAge));
	}

	[Fact]
	public async Task Return_UserSearchResult_With_MaximumChildAge_Filter()
	{
		// Arrange
		var filter = new UserSearchFilter { MaximumChildAge = _faker.Random.Number(1, 10) };
		var users = CreateTestUsers(5);
		// Ensure at least one user has a child with the specified maximum age
		users[0].ChildProfiles.Add(new ChildProfile
		{
			// 3 minutes is added to ensure the test does not suffer from timing issues
			DateOfBirth = DateTime.UtcNow.AddYears(-filter.MaximumChildAge.Value).AddMinutes(3),
			FirstName = _faker.Name.FirstName()
		});
		await _context.UserProfiles.ExecuteDeleteAsync();
		_context.UserProfiles.AddRange(users);
		await _context.SaveChangesAsync();

		// Act
		var result = await _sut.GetUsersAsync(filter);

		// Assert
		result.TotalCount.Should().Be(1);
		result.Users
			.Should()
			.ContainSingle(user => user.Children.Any(child =>
				child.Age <= filter.MaximumChildAge));
	}

	[Theory]
	[InlineData(2, 13, 0)]
	[InlineData(6, 13, 1)]
	[InlineData(2, 9, 1)]
	[InlineData(5, 10, 0)]
	public async Task Age_Range_Has_To_Match_One_Child(int youngest, int oldest, int expectedCount)
	{
		// Arrange
		var name = $"Age{Guid.NewGuid():N}";
		var user = CreateTestUsers(1)[0];
		user.LastName = name;
		user.ChildProfiles.AddRange(new[] { youngest, oldest }.Select(age => new ChildProfile
		{
			FirstName = _faker.Name.FirstName(),
			DateOfBirth = DateTime.UtcNow.AddYears(-age).AddDays(-7)
		}));
		_context.UserProfiles.Add(user);
		await _context.SaveChangesAsync();

		// Act
		var result = await _sut.GetUsersAsync(new UserSearchFilter { Name = name, MinimumChildAge = 6, MaximumChildAge = 9 });

		// Assert
		result.TotalCount.Should().Be(expectedCount);
	}

	[Fact]
	public async Task Age_And_Gender_Have_To_Match_The_Same_Child()
	{
		// Arrange
		var name = $"Gender{Guid.NewGuid():N}";
		var user = CreateTestUsers(1)[0];
		user.LastName = name;
		user.ChildProfiles.AddRange([
			new ChildProfile { FirstName = "Ella", Gender = Gender.Female, DateOfBirth = DateTime.UtcNow.AddYears(-2).AddDays(-7) },
			new ChildProfile { FirstName = "Viggo", Gender = Gender.Male, DateOfBirth = DateTime.UtcNow.AddYears(-7).AddDays(-7) }
		]);
		_context.UserProfiles.Add(user);
		await _context.SaveChangesAsync();
		var filter = new UserSearchFilter { Name = name, MinimumChildAge = 6, MaximumChildAge = 9, ChildGender = Gender.Female };

		// Act
		var result = await _sut.GetUsersAsync(filter);

		// Assert
		result.TotalCount.Should().Be(0);
	}

	[Fact]
	public async Task Result_Has_A_Short_Description_And_Leaves_Out_The_Current_User()
	{
		// Arrange
		var name = $"Self{Guid.NewGuid():N}";
		var users = CreateTestUsers(2);
		users.ForEach(user => user.LastName = name);
		users[0].Description = "<p>Vi <strong>hjemmeunderviser</strong>.</p><p>Skriv gerne!</p>";
		_context.UserProfiles.AddRange(users);
		await _context.SaveChangesAsync();
		var (other, currentUser) = (users[0].Id, users[1].Id);

		// Act
		var result = await _sut.GetUsersAsync(new UserSearchFilter { Name = name }, currentUser);

		// Assert
		var found = result.Users.Should().ContainSingle().Subject;
		found.Id.Should().Be(other);
		found.ShortDescription.Should().Be("Vi hjemmeunderviser. Skriv gerne!");
	}

	[Fact]
	public async Task Everyone_Is_Shown_Nearest_First_Without_A_Distance()
	{
		// Arrange
		var name = $"Near{Guid.NewGuid():N}";
		var users = CreateTestUsers(3);
		users.ForEach(user => user.LastName = name);
		var aarhus = new NetTopologySuite.Geometries.Point(10.2, 56.16) { SRID = 4326 };
		users[1].Location = new NetTopologySuite.Geometries.Point(10.39, 55.4) { SRID = 4326 };
		users[2].Location = aarhus;
		_context.UserProfiles.AddRange(users);
		await _context.SaveChangesAsync();
		string[] expected = [users[2].Id, users[1].Id, users[0].Id];
		_locationServiceMock.GetLocationFromZipCodeAsync("8000 Aarhus C", Arg.Any<CancellationToken>())
			.Returns(new LocationResult(aarhus, 8000, "Aarhus C"));

		// Act
		var result = await _sut.GetUsersAsync(new UserSearchFilter { Name = name, Location = "8000 Aarhus C" });

		// Assert
		result.Users.Select(user => user.Id).Should().Equal(expected);
	}

	[Fact]
	public async Task Return_UserSearchResult_With_Location_Filter()
	{
		// Arrange
		const int zipCode = 8000;
		const string location = "8000 Aarhus";
		var filter = new UserSearchFilter { Location = location, WithinRadiusKilometers = 3 };
		var users = CreateTestUsers(5);

		// Create a point for Aarhus (approximate coordinates)
		var geometryFactory = new NetTopologySuite.Geometries.GeometryFactory(new NetTopologySuite.Geometries.PrecisionModel(), 4326);
		var aarhusPoint = geometryFactory.CreatePoint(new NetTopologySuite.Geometries.Coordinate(10.203921, 56.162939));

		users[0].ZipCode = zipCode;
		users[0].Location = aarhusPoint;
		await _context.UserProfiles.ExecuteDeleteAsync();
		_context.UserProfiles.AddRange(users);
		await _context.SaveChangesAsync();

		_locationServiceMock.GetLocationFromZipCodeAsync(location, Arg.Any<CancellationToken>())
			.Returns(new LocationResult(aarhusPoint, zipCode, "Aarhus"));

		// Act
		var result = await _sut.GetUsersAsync(filter);

		// Assert
		result.TotalCount.Should().Be(1);
		result.Users
			.Should()
			.ContainSingle(user => user.ZipCode != null &&
								   filter.Location.Contains(user.ZipCode.ToString()!));
	}

	private static List<UserProfile> CreateTestUsers(int count)
	{
		var users = new Faker<UserProfile>()
			.RuleFor(u => u.FirstName, f => f.Name.FirstName())
			.RuleFor(u => u.LastName, f => f.Name.LastName())
			.RuleFor(u => u.UserName, f => f.Internet.UserName())
			.RuleFor(u => u.SearchableName, (_, user) => $"{user.FirstName}{user.LastName}{user.UserName}")
			.RuleFor(u => u.Id, _ => NewId.NextGuid().ToString())
			.Generate(count);

		return users;
	}
}
