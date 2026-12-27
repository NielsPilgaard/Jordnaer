using System.Text.RegularExpressions;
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
public class UserSearchTests : PlaywrightTest
{
	[Test]
	public async Task Families_Are_Shown_Without_Pressing_A_Search_Button()
	{
		var page = await OpenAsync();

		await Expect(page.Locator(".family-card").First).ToBeVisibleAsync();
		await Expect(page.Locator("#families-title")).ToHaveTextAsync(new Regex("^\\s*\\d+ famili"));
		await page.CloseAsync();
	}

	[Test]
	public async Task Name_And_Age_Narrow_The_Result_And_Can_Be_Reset()
	{
		var lastName = await AddFamilyAsync();
		var page = await OpenAsync();
		var card = page.Locator(".family-card").Filter(new LocatorFilterOptions { HasText = lastName });
		var reset = page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Nulstil søgning" });

		await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Flere filtre" }).ClickAsync();
		await page.GetByLabel("Navn").FillAsync(lastName);

		await Expect(page.Locator("#families-title")).ToHaveTextAsync("1 familie");
		await Expect(card).ToContainTextAsync("Vi hjemmeunderviser.");
		await Expect(card.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Skriv til Freja" })).ToBeVisibleAsync();

		// The children are 2 and 13, so nobody is between 6 and 9
		var ageGroup = page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "6 til 9 år" });
		await ageGroup.ClickAsync();
		await Expect(ageGroup).ToHaveAttributeAsync("aria-pressed", "true");
		await Expect(card).ToHaveCountAsync(0);

		await reset.ClickAsync();
		await Expect(ageGroup).ToHaveAttributeAsync("aria-pressed", "false");
		await Expect(page.GetByLabel("Navn")).ToHaveValueAsync("");
		await Expect(page.Locator(".family-card").First).ToBeVisibleAsync();
		await page.CloseAsync();
	}

	private static async Task<IPage> OpenAsync()
	{
		var page = await SetUpFixture.Context.NewPageAsync();
		await page.GotoAsync($"{SetUpFixture.BaseUrl}/users");
		await page.Locator(".family-card, .empty-result").First.WaitForAsync();
		return page;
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
