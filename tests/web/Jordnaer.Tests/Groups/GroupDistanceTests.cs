using FluentAssertions;
using Jordnaer.Database;
using Jordnaer.Features.GroupSearch;
using Jordnaer.Features.Profile;
using Jordnaer.Features.Search;
using Jordnaer.Shared;
using Jordnaer.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NetTopologySuite.Geometries;
using NSubstitute;
using Xunit;
using ZiggyCreatures.Caching.Fusion;

namespace Jordnaer.Tests.Groups;

[Trait("Category", "IntegrationTest")]
[Collection(nameof(SqlServerContainerCollection))]
public class GroupDistanceTests(SqlServerContainer<JordnaerDbContext> sqlServerContainer)
{
	private readonly string _name = $"Distance {Guid.NewGuid():N}";
	private readonly ZipCodeService _zipCodeService = new();

	[Fact]
	public async Task Distance_IsMeasuredToTheZipCode_NeverToTheAddress()
	{
		var addressInAarhus = LocationOf(8000);

		var group = await AddAndFindAsync(5000, LocationOf(5000), addressInAarhus, searchFor: "8000 Aarhus C");

		group.DistanceKilometers.Should().BeInRange(80, 95);
	}

	[Fact]
	public async Task Distance_IsZero_InTheSameZipCode()
	{
		// Zip code centers saved earlier may differ a little from the current ones
		var olderCenter = new Point(10.21, 56.16) { SRID = 4326 };

		var group = await AddAndFindAsync(8000, olderCenter, olderCenter, searchFor: "8000 Aarhus C");

		group.DistanceKilometers.Should().Be(0);
	}

	[Fact]
	public async Task Distance_IsUnknown_WhenTheGroupOrTheSearchHasNoZipCode()
	{
		(await AddAndFindAsync(null, null, null, searchFor: "8000 Aarhus C")).DistanceKilometers.Should().BeNull();
		(await AddAndFindAsync(8000, LocationOf(8000), LocationOf(8000), searchFor: null)).DistanceKilometers.Should().BeNull();
	}

	private async Task<GroupSlim> AddAndFindAsync(int? zipCode, Point? zipCodeLocation, Point? location, string? searchFor)
	{
		await using var context = sqlServerContainer.CreateContext();
		var id = Guid.NewGuid();
		context.Groups.Add(new Group
		{
			Id = id,
			Name = $"{_name} {id:N}",
			ShortDescription = "Test",
			ZipCode = zipCode,
			ZipCodeLocation = zipCodeLocation,
			Location = location
		});
		await context.SaveChangesAsync();

		var contextFactory = Substitute.For<IDbContextFactory<JordnaerDbContext>>();
		contextFactory.CreateDbContextAsync().ReturnsForAnyArgs(_ => sqlServerContainer.CreateContext());
		var service = new GroupSearchService(contextFactory,
			new LocationService(Substitute.For<IAdressevaelgerClient>(), _zipCodeService, NullLogger<LocationService>.Instance),
			new FusionCache(new FusionCacheOptions()));

		var result = await service.GetGroupsAsync(new GroupSearchFilter { Name = _name, Location = searchFor });

		return result.Groups.Single(group => group.Id == id);
	}

	private Point LocationOf(int zipCode)
	{
		var found = _zipCodeService.Find($"{zipCode}")!;
		return new Point(found.Longitude, found.Latitude) { SRID = 4326 };
	}
}

[Trait("Category", "UnitTest")]
public class GroupDistanceTextTests
{
	[Theory]
	[InlineData(null, null)]
	[InlineData(0d, "Samme postnummer")]
	[InlineData(0.4, "Under 1 km")]
	[InlineData(3.24, "3,2 km")]
	[InlineData(9.0, "9 km")]
	[InlineData(9.98, "10 km")]
	[InlineData(86.7, "87 km")]
	public void DisplayDistance_IsShort(double? kilometers, string? expected) =>
		new GroupSlim
		{
			Name = "Legegruppe",
			ShortDescription = "Vi leger",
			Description = null,
			Categories = [],
			DistanceKilometers = kilometers
		}.DisplayDistance().Should().Be(expected);
}
