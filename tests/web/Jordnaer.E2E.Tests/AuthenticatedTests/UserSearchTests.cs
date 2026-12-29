using System.Text.RegularExpressions;
using Jordnaer.Database;
using Jordnaer.E2E.Tests.Infrastructure;
using Jordnaer.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright.NUnit;
using NUnit.Framework;

namespace Jordnaer.E2E.Tests.AuthenticatedTests;

[Parallelizable(ParallelScope.None)]
[TestFixture]
[Category(nameof(TestCategory.UI))]
[Category(nameof(TestCategory.Authenticated))]
public class UserSearchTests : BrowserTest
{
	[Test]
	public async Task Families_Are_Shown_Without_Pressing_A_Search_Button()
	{
		var page = await SetUpFixture.Context.NewPageAsync();
		var search = page.CreateUserSearchPage();
		await search.NavigateAsync(SetUpFixture.BaseUrl);

		await Expect(search.FamilyCards.First).ToBeVisibleAsync();
		await Expect(search.ResultTitle).ToHaveTextAsync(new Regex("^\\s*\\d+ famili"));
		await page.CloseAsync();
	}

	[Test]
	public async Task Name_And_Age_Narrow_The_Result_And_Can_Be_Reset()
	{
		var lastName = await AddFamilyAsync();
		var page = await SetUpFixture.Context.NewPageAsync();
		var search = page.CreateUserSearchPage();
		await search.NavigateAsync(SetUpFixture.BaseUrl);
		var card = search.GetFamilyCard(lastName);

		await search.SearchByNameAsync(lastName);

		await Expect(search.ResultTitle).ToHaveTextAsync("1 familie");
		await Expect(card).ToContainTextAsync("Vi hjemmeunderviser.");
		await Expect(search.GetWriteButton("Freja")).ToBeVisibleAsync();

		// The children are 2 and 13, so nobody is between 6 and 9
		var ageGroup = search.GetAgeGroup("6 til 9 år");
		await ageGroup.ClickAsync();
		await Expect(ageGroup).ToHaveAttributeAsync("aria-pressed", "true");
		await Expect(card).ToHaveCountAsync(0);

		await search.ResetButton.ClickAsync();
		await Expect(ageGroup).ToHaveAttributeAsync("aria-pressed", "false");
		await Expect(search.Name).ToHaveValueAsync("");
		await Expect(search.FamilyCards.First).ToBeVisibleAsync();
		await page.CloseAsync();
	}

	[Test]
	public async Task Family_Without_A_Chat_Can_Be_Written_To()
	{
		var lastName = await AddFamilyAsync();
		var page = await SetUpFixture.Context.NewPageAsync();
		var search = page.CreateUserSearchPage();
		await search.NavigateAsync(SetUpFixture.BaseUrl);
		await search.SearchByNameAsync(lastName);
		await Expect(search.ResultTitle).ToHaveTextAsync("1 familie");

		await search.StartChatAsync("Freja", "Hej Freja");

		await Expect(search.MessageSentButton).ToBeVisibleAsync();
		await page.CloseAsync();
	}

	private static async Task<string> AddFamilyAsync()
	{
		var id = Guid.NewGuid().ToString();
		var lastName = $"Test{id[..8]}";
		await using var context = await SetUpFixture.Services.GetRequiredService<IDbContextFactory<JordnaerDbContext>>().CreateDbContextAsync();
		context.UserProfiles.Add(new UserProfile
		{
			Id = id,
			UserName = lastName,
			FirstName = "Freja",
			LastName = lastName,
			Description = "<p>Vi <strong>hjemmeunderviser</strong>.</p>",
			ChildProfiles = [
				new ChildProfile { FirstName = "Ella", DateOfBirth = DateTime.UtcNow.AddYears(-2).AddDays(-7) },
				new ChildProfile { FirstName = "Viggo", DateOfBirth = DateTime.UtcNow.AddYears(-13).AddDays(-7) }
			]
		});
		await context.SaveChangesAsync();
		return lastName;
	}
}
