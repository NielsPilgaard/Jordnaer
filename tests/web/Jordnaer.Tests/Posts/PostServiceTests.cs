using FluentAssertions;
using Jordnaer.Database;
using Jordnaer.Features.Authentication;
using Jordnaer.Features.Posts;
using Jordnaer.Shared;
using Jordnaer.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Xunit;

namespace Jordnaer.Tests.Posts;

[Trait("Category", "IntegrationTest")]
[Collection(nameof(SqlServerContainerCollection))]
public class PostServiceTests(SqlServerContainer<JordnaerDbContext> sqlServerContainer)
{
	[Fact]
	public async Task CreatePostAsync_KeepsTheCategoryName_WhenTheSubmittedNameIsOutdated()
	{
		// Arrange
		await using var context = sqlServerContainer.CreateContext();
		var userId = Guid.NewGuid().ToString();
		var category = new Jordnaer.Shared.Category { Name = $"Category {Guid.NewGuid():N}" };
		context.UserProfiles.Add(new UserProfile { Id = userId });
		context.Categories.Add(category);
		await context.SaveChangesAsync();

		var contextFactory = Substitute.For<IDbContextFactory<JordnaerDbContext>>();
		contextFactory.CreateDbContextAsync().ReturnsForAnyArgs(_ => sqlServerContainer.CreateContext());
		var postService = new PostService(contextFactory, new CurrentUser());
		var post = new Post
		{
			Id = Guid.NewGuid(),
			Text = "Test",
			UserProfileId = userId,
			Categories = [new Jordnaer.Shared.Category { Id = category.Id, Name = "Outdated name" }]
		};

		// Act
		await postService.CreatePostAsync(post);

		// Assert
		var saved = (await postService.GetPostAsync(post.Id)).AsT0;
		saved.Categories.Should().Equal(category.Name);
		saved.CategoryIds.Should().Equal(category.Id);
	}
}
