using Jordnaer.E2E.Tests.Infrastructure;
using Microsoft.Playwright;

namespace Jordnaer.E2E.Tests.PageObjects;

/// <summary>
/// Page Object Model for managing a group's members (/groups/{name}/members).
/// </summary>
public class GroupMembersPage(IPage page)
{
	public async Task NavigateToAsync(string baseUrl, string groupName)
	{
		await page.GotoAsync($"{baseUrl}/groups/{Uri.EscapeDataString(groupName)}/members");
		await page.WaitForBlazorAsync();
	}

	public ILocator GetMember(string displayName) =>
		page.GetByRole(AriaRole.Listitem).Filter(new LocatorFilterOptions { HasText = displayName });

	public ILocator GetOrdinaryMember(string displayName) =>
		GetMember(displayName).GetByText("Medlem", new LocatorGetByTextOptions { Exact = true });

	/// <summary>
	/// The list changes before the change is saved, so wait for this before relying on it elsewhere.
	/// </summary>
	public ILocator SavedMessage(string displayName) =>
		page.GetByText($"{displayName}'s medlemskab blev opdateret.");

	public ILocator AddButton(string displayName) =>
		page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = $"Tilføj {displayName}" });

	public Task ApproveAsync(string displayName) =>
		GetMember(displayName).GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Godkend" }).ClickAsync();

	public async Task MakeAdministratorAsync(string displayName)
	{
		await ChooseInMenuAsync(displayName, "Redigér");
		await Dialog.GetByLabel("Adgang").SelectOptionAsync("Administrator");
		await AnswerDialogAsync("Gem");
	}

	public async Task RemoveAsync(string displayName)
	{
		await ChooseInMenuAsync(displayName, "Fjern");
		await AnswerDialogAsync("Fjern medlem");
	}

	private ILocator Dialog => page.GetByRole(AriaRole.Dialog);

	private async Task ChooseInMenuAsync(string displayName, string item)
	{
		await GetMember(displayName).GetByRole(AriaRole.Button).ClickAsync();
		await page.Locator(".mud-menu-item", new PageLocatorOptions { HasText = item }).ClickAsync();
	}

	private async Task AnswerDialogAsync(string answer)
	{
		await Dialog.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = answer, Exact = true }).ClickAsync();
		await Dialog.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Detached });
	}
}
