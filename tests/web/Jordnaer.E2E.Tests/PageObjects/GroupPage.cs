using Jordnaer.E2E.Tests.Infrastructure;
using Microsoft.Playwright;

namespace Jordnaer.E2E.Tests.PageObjects;

/// <summary>
/// Page Object Model for the Groups area (/groups).
/// Encapsulates selectors and actions to reduce coupling between tests and UI structure.
/// </summary>
public class GroupPage(IPage page)
{
	private const string GroupsUrl = "/groups";
	private const string CreateGroupUrl = "/groups/create";

	// Create group form
	private ILocator GroupNameField => page.GetByLabel("Gruppenavn");
	private ILocator ShortDescriptionField => page.GetByLabel("Kort beskrivelse");
	private ILocator CreateGroupButton => page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Opret Gruppe" });

	public ILocator MyGroups => page.Locator(".group-tile");
	public ILocator ShowAllButton => page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Vis alle" });

	public async Task NavigateToMyGroupsAsync(string baseUrl)
	{
		await NavigateToAsync(baseUrl, GroupsUrl);
		await MyGroups.First.WaitForAsync();

		if (await ShowAllButton.IsVisibleAsync())
		{
			await ShowAllButton.ClickAsync();
		}
	}

	public Task NavigateToCreateGroupAsync(string baseUrl) =>
		NavigateToAsync(baseUrl, CreateGroupUrl);

	private async Task NavigateToAsync(string baseUrl, string route)
	{
		await page.GotoAsync($"{baseUrl}{route}");
		await page.WaitForBlazorAsync();
	}

	public async Task FillGroupNameAsync(string name)
	{
		await GroupNameField.FillAsync(name);
	}

	public async Task FillShortDescriptionAsync(string description)
	{
		await ShortDescriptionField.FillAsync(description);
	}

	public async Task SubmitCreateGroupAsync()
	{
		await CreateGroupButton.ClickAsync();
		await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
	}

	public async Task CreateGroupAsync(string name, string description)
	{
		await FillGroupNameAsync(name);
		await FillShortDescriptionAsync(description);
		await SubmitCreateGroupAsync();
	}

	public ILocator GetGroupByName(string groupName) =>
		MyGroups.Filter(new LocatorFilterOptions { HasText = groupName });
}
