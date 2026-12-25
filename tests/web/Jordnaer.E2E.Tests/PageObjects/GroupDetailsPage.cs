using Jordnaer.E2E.Tests.Infrastructure;
using Microsoft.Playwright;

namespace Jordnaer.E2E.Tests.PageObjects;

/// <summary>
/// Page Object Model for one group's page (/groups/{name}).
/// </summary>
public class GroupDetailsPage(IPage page)
{
	public ILocator AcceptButton => Button("Acceptér");
	public ILocator JoinButton => Button("Bliv medlem");
	/// <summary>
	/// Logged-out visitors get a link to sign up.
	/// </summary>
	public ILocator SignUpLink => page.GetByRole(AriaRole.Link, new PageGetByRoleOptions { Name = "Bliv medlem", Exact = true });
	public ILocator RequestSentButton => Button("Anmodning sendt");
	public ILocator WritePostButton => Button("Skriv opslag");
	public ILocator PostField => page.GetByPlaceholder("Del noget med gruppen...");
	public ILocator MembersOnlyNotice => page.GetByText("Opslag er kun for medlemmer");

	private ILocator MenuButton => Button("Flere valg");
	private ILocator LeaveMenuItem => page.Locator(".mud-menu-item", new PageLocatorOptions { HasText = "Forlad gruppen" });
	private ILocator LeaveDialog => page.GetByRole(AriaRole.Dialog);

	public async Task NavigateToAsync(string baseUrl, string groupName)
	{
		await page.GotoAsync($"{baseUrl}/groups/{Uri.EscapeDataString(groupName)}");
		await page.WaitForBlazorAsync();
	}

	public Task LeaveAsync() => OpenLeaveDialogAndAnswerAsync("Forlad gruppen");

	public Task CancelLeaveAsync() => OpenLeaveDialogAndAnswerAsync("Annuller");

	private async Task OpenLeaveDialogAndAnswerAsync(string answer)
	{
		await MenuButton.ClickAsync();
		await LeaveMenuItem.ClickAsync();
		await LeaveDialog.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = answer, Exact = true }).ClickAsync();
		await LeaveDialog.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Hidden });
	}

	private ILocator Button(string name) =>
		page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = name, Exact = true });
}
