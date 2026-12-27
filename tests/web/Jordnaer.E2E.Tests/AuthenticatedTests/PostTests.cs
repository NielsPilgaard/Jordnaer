using Jordnaer.Database;
using Jordnaer.E2E.Tests.Infrastructure;
using Jordnaer.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using Microsoft.Playwright.NUnit;
using NUnit.Framework;

namespace Jordnaer.E2E.Tests.AuthenticatedTests;

[Parallelizable(ParallelScope.None)]
[TestFixture]
[Category(nameof(TestCategory.UI))]
[Category(nameof(TestCategory.Authenticated))]
public class PostTests : BrowserTest
{
	private const string TestPostContent = "Dette er en automatisk E2E test opslag";

	[Test]
	[Order(1)]
	public async Task Create_Post_Appears_In_Feed()
	{
		var page = await SetUpFixture.Context.NewPageAsync();
		var postPage = page.CreatePostPage();

		await postPage.NavigateAsync(SetUpFixture.BaseUrl);
		await postPage.CreatePostAsync(TestPostContent);

		await Expect(postPage.GetPostWithContent(TestPostContent)).ToBeVisibleAsync();

		await page.CloseAsync();
	}

	[Test]
	[Order(2)]
	public async Task Delete_Post_Removes_It_From_Feed()
	{
		var page = await SetUpFixture.Context.NewPageAsync();
		var postPage = page.CreatePostPage();

		await postPage.NavigateAsync(SetUpFixture.BaseUrl);

		// Ensure the post exists first
		var postLocator = postPage.GetPostWithContent(TestPostContent);
		if (!await postLocator.IsVisibleAsync())
		{
			// Create it if not present from previous test
			await postPage.CreatePostAsync(TestPostContent);
		}

		await postPage.DeletePostAsync(TestPostContent);

		await Expect(postPage.GetPostWithContent(TestPostContent)).ToBeHiddenAsync();

		await page.CloseAsync();
	}

	[Test]
	public async Task Search_Narrows_The_Feed_And_Can_Be_Reset()
	{
		var (words, _) = await AddPostByUserBAsync();
		var page = await SetUpFixture.Context.NewPageAsync();
		var postPage = page.CreatePostPage();
		await postPage.NavigateAsync(SetUpFixture.BaseUrl);

		await postPage.SearchForAsync(words);
		await Expect(postPage.Title).ToHaveTextAsync("1 opslag passer");
		await Expect(postPage.GetPostCards()).ToHaveCountAsync(1);

		// The post has no categories
		var category = postPage.CategoryFilter("Legeaftale");
		await category.ClickAsync();
		await Expect(category).ToHaveAttributeAsync("aria-pressed", "true");
		await Expect(postPage.GetPostCards()).ToHaveCountAsync(0);

		await postPage.ResetAsync();
		await Expect(postPage.Title).ToHaveTextAsync("Nyeste opslag");
		await Expect(category).ToHaveAttributeAsync("aria-pressed", "false");
		await Expect(postPage.GetPostWithContent(words)).ToBeVisibleAsync();

		await page.CloseAsync();
	}

	[Test]
	public async Task Editing_A_Post_Keeps_Its_Category_And_Changes_The_Text()
	{
		var words = $"Vi mødes ved søen {Guid.NewGuid():N}";
		await using (var context = await SetUpFixture.Services.GetRequiredService<IDbContextFactory<JordnaerDbContext>>().CreateDbContextAsync())
		{
			var userA = await context.UserProfiles.SingleAsync(user => user.UserName == E2eWebApplicationFactory.UserAEmail);
			var category = await context.Categories.SingleAsync(category => category.Name == "Legeaftale");
			context.Posts.Add(new Post { Id = Guid.NewGuid(), Text = words, UserProfileId = userA.Id, Categories = [category], CreatedUtc = DateTimeOffset.UtcNow });
			await context.SaveChangesAsync();
		}

		var page = await SetUpFixture.Context.NewPageAsync();
		var postPage = page.CreatePostPage();
		await postPage.NavigateAsync(SetUpFixture.BaseUrl);

		await postPage.EditPostAsync(words, $"{words} på lørdag");

		var post = postPage.GetPostWithContent($"{words} på lørdag");
		await Expect(post).ToBeVisibleAsync();
		await Expect(post).ToContainTextAsync("Legeaftale");
		await page.CloseAsync();
	}

	[Test]
	public async Task Only_Logged_In_Visitors_Can_Write_To_The_Author()
	{
		var (words, postId) = await AddPostByUserBAsync();
		var page = await SetUpFixture.Context.NewPageAsync();
		var anonymousPage = await SetUpFixture.Browser.NewPageAsync();

		await page.GotoAsync($"{SetUpFixture.BaseUrl}/posts/{postId}");
		await anonymousPage.GotoAsync($"{SetUpFixture.BaseUrl}/posts/{postId}");

		await Expect(page.CreatePostPage().GetPostWithContent(words)).ToContainTextAsync("Skriv til");
		await Expect(anonymousPage.CreatePostPage().GetPostWithContent(words)).ToBeVisibleAsync();
		await Expect(anonymousPage.GetByText("Skriv til")).ToHaveCountAsync(0);

		await anonymousPage.CloseAsync();
		await page.CloseAsync();
	}

	[Test]
	public async Task Search_Is_Behind_A_Button_On_A_Phone()
	{
		var page = await SetUpFixture.Browser.NewPageAsync(new BrowserNewPageOptions { ViewportSize = new ViewportSize { Width = 390, Height = 844 } });
		var postPage = page.CreatePostPage();
		await postPage.NavigateAsync(SetUpFixture.BaseUrl);
		var words = page.GetByLabel("Ord i opslaget");
		await Expect(words).ToBeHiddenAsync();

		await postPage.SearchToggle.ClickAsync();

		await Expect(postPage.SearchToggle).ToHaveAttributeAsync("aria-expanded", "true");
		await Expect(words).ToBeVisibleAsync();
		await page.CloseAsync();
	}

	private static async Task<(string Words, Guid Id)> AddPostByUserBAsync()
	{
		var id = Guid.NewGuid();
		var words = $"Hvem vil med i skoven {id:N}";
		await using var context = await SetUpFixture.Services.GetRequiredService<IDbContextFactory<JordnaerDbContext>>().CreateDbContextAsync();
		var userB = await context.UserProfiles.SingleAsync(user => user.UserName == E2eWebApplicationFactory.UserBEmail);
		context.Posts.Add(new Post { Id = id, Text = words, UserProfileId = userB.Id, CreatedUtc = DateTimeOffset.UtcNow });
		await context.SaveChangesAsync();
		return (words, id);
	}
}
