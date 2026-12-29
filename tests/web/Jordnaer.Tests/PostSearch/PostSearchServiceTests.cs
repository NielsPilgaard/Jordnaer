using FluentAssertions;
using Jordnaer.Database;
using Jordnaer.Features.PostSearch;
using Jordnaer.Features.Profile;
using Jordnaer.Shared;
using Jordnaer.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NetTopologySuite.Geometries;
using NSubstitute;
using Xunit;

namespace Jordnaer.Tests.PostSearch;

[Trait("Category", "IntegrationTest")]
[Collection(nameof(SqlServerContainerCollection))]
public class PostSearchServiceTests
{
	private const string Aarhus = "8000 Aarhus C";
	private static readonly Point AarhusLocation = new(10.2, 56.16) { SRID = 4326 };
	private static readonly Point OdenseLocation = new(10.39, 55.4) { SRID = 4326 };

	// Other tests use the same database, so every post has a word of its own
	private readonly string _word = $"Ord{Guid.NewGuid():N}";
	private readonly JordnaerDbContext _context;
	private readonly PostSearchService _sut;

	public PostSearchServiceTests(SqlServerContainer<JordnaerDbContext> sqlServerContainer)
	{
		_context = sqlServerContainer.CreateContext();
		var contextFactory = Substitute.For<IDbContextFactory<JordnaerDbContext>>();
		contextFactory.CreateDbContextAsync().ReturnsForAnyArgs(_ => sqlServerContainer.CreateContext());
		var locationService = Substitute.For<ILocationService>();
		locationService.GetLocationFromZipCodeAsync(Aarhus, Arg.Any<CancellationToken>()).Returns(new LocationResult(AarhusLocation, 8000, "Aarhus C"));

		_sut = new PostSearchService(contextFactory, locationService, NullLogger<PostSearchService>.Instance);
	}

	[Theory]
	[InlineData(10, 1)]
	[InlineData(null, 2)]
	public async Task Distance_LimitsThePosts_AndWithoutItTheWholeCountryIsShown(int? kilometers, int expectedCount)
	{
		await AddPostsAsync(NewPost(AarhusLocation), NewPost(OdenseLocation));

		var result = await SearchAsync(new PostSearchFilter { Location = Aarhus, WithinRadiusKilometers = kilometers });

		result.TotalCount.Should().Be(expectedCount);
	}

	[Fact]
	public async Task Category_LimitsThePosts()
	{
		var category = new Shared.Category { Name = _word };
		var expected = NewPost(categories: category);
		await AddPostsAsync(expected, NewPost());

		var result = await SearchAsync(new PostSearchFilter { Categories = [_word] });

		result.Posts.Should().ContainSingle().Which.Id.Should().Be(expected.Id);
	}

	[Fact]
	public async Task Pages_ShowTheNewestPostsFirst()
	{
		var posts = Enumerable.Range(0, 3).Select(hours => NewPost(hoursOld: hours)).ToArray();
		await AddPostsAsync(posts);

		var firstPage = await SearchAsync(new PostSearchFilter { PageSize = 2 });
		var secondPage = await SearchAsync(new PostSearchFilter { PageSize = 2 }, firstPage.NextCursor);

		firstPage.TotalCount.Should().Be(3);
		secondPage.TotalCount.Should().Be(3);
		secondPage.NextCursor.Should().BeNull();
		firstPage.Posts.Concat(secondPage.Posts).Select(post => post.Id).Should().Equal(posts.Select(post => post.Id));
	}

	[Fact]
	public async Task NextPage_IsNotMovedByANewerPost()
	{
		var posts = Enumerable.Range(1, 3).Select(hours => NewPost(hoursOld: hours)).ToArray();
		await AddPostsAsync(posts);
		var firstPage = await SearchAsync(new PostSearchFilter { PageSize = 2 });
		_context.Posts.Add(NewPost());
		await _context.SaveChangesAsync();

		var secondPage = await SearchAsync(new PostSearchFilter { PageSize = 2 }, firstPage.NextCursor);

		secondPage.Posts.Should().ContainSingle().Which.Id.Should().Be(posts[2].Id);
	}

	private async Task<PostSearchResult> SearchAsync(PostSearchFilter filter, string? cursor = null) =>
		(await _sut.GetPostsAsync(filter with { Contents = _word }, cursor)).AsT0;

	private Post NewPost(Point? location = null, int hoursOld = 0, params Shared.Category[] categories) => new()
	{
		Id = Guid.NewGuid(),
		Text = $"Et opslag med {_word} i midten",
		UserProfileId = _word,
		Location = location,
		Categories = [.. categories],
		CreatedUtc = DateTimeOffset.UtcNow.AddHours(-hoursOld)
	};

	private async Task AddPostsAsync(params Post[] posts)
	{
		_context.UserProfiles.Add(new UserProfile { Id = _word, UserName = _word });
		_context.Posts.AddRange(posts);
		await _context.SaveChangesAsync();
	}
}
