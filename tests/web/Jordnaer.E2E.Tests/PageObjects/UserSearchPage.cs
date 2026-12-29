using Jordnaer.E2E.Tests.Infrastructure;
using Microsoft.Playwright;

namespace Jordnaer.E2E.Tests.PageObjects;

/// <summary>
/// Page Object Model for the family search page (/users).
/// </summary>
public class UserSearchPage(IPage page)
{
	public ILocator ResultTitle => page.Locator("#families-title");

	public ILocator FamilyCards => page.Locator(".family-card");

	public ILocator Name => page.GetByLabel("Navn");

	public ILocator ResetButton => page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Nulstil søgning" });

	public ILocator MessageSentButton => page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Besked sendt" });

	public ILocator GetFamilyCard(string name) => FamilyCards.Filter(new LocatorFilterOptions { HasText = name });

	public ILocator GetWriteButton(string firstName) =>
		page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = $"Skriv til {firstName}" });

	/// <param name="name">For example "6 til 9 år"</param>
	public ILocator GetAgeGroup(string name) => page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = name });

	public async Task NavigateAsync(string baseUrl)
	{
		await page.GotoAsync($"{baseUrl}/users");
		await page.WaitForBlazorAsync();
		await page.Locator(".family-card, .empty-result").First.WaitForAsync();
	}

	public async Task SearchByNameAsync(string name)
	{
		await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Flere filtre" }).ClickAsync();
		await Name.FillAsync(name);
	}

	/// <summary>
	/// Writes to a family that the visitor has no chat with yet.
	/// </summary>
	public async Task StartChatAsync(string firstName, string message)
	{
		await GetWriteButton(firstName).ClickAsync();
		var input = page.GetByRole(AriaRole.Dialog).GetByRole(AriaRole.Textbox);
		await input.FillAsync(message);
		await input.PressAsync("Enter");
	}
}
