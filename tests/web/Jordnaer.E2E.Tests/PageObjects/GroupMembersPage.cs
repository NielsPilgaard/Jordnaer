using Microsoft.Playwright;

namespace Jordnaer.E2E.Tests.PageObjects;

/// <summary>
/// Page Object Model for managing a group's members (/groups/{name}/members), on a wide screen.
/// </summary>
public class GroupMembersPage(IPage page)
{
	public Task NavigateToAsync(string baseUrl, string groupName) =>
		page.GotoAsync($"{baseUrl}/groups/{Uri.EscapeDataString(groupName)}/members",
			new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });

	public ILocator GetMember(string displayName) =>
		page.GetByRole(AriaRole.Row).Filter(new LocatorFilterOptions { HasText = displayName });

	public async Task ApproveAsync(string displayName)
	{
		await GetMember(displayName).GetByRole(AriaRole.Button).ClickAsync();
		await page.Locator(".mud-menu-item", new PageLocatorOptions { HasText = "Godkend" }).ClickAsync();
	}
}
