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
	public ILocator RequestSentMessage => page.GetByText("Din anmodning er sendt.");
	public ILocator WithdrawRequestButton => Button("Fortryd anmodning");
	public ILocator WritePostButton => Button("Skriv opslag");
	public ILocator PostField => page.GetByPlaceholder("Del noget med gruppen...");
	public ILocator MembersOnlyNotice => page.GetByText("Opslag er kun for medlemmer");

	public ILocator InviteQrCode => page.GetByAltText("QR-kode med link til invitationen");

	public ILocator InviteClosedConfirmation => page.GetByText("Invitationen er lukket.");
	public ILocator InviteClosedNotice => page.GetByText("Invitationen virker ikke længere");
	public ILocator SeeGroupLink => page.GetByRole(AriaRole.Link, new PageGetByRoleOptions { Name = "Se gruppen" });

	public ILocator WriteToGroupButton => Button("Skriv til gruppen");
	public ILocator MessageSentConfirmation => page.GetByText("Beskeden er sendt til gruppen");

	private ILocator MenuButton => Button("Flere valg");
	private ILocator LeaveMenuItem => page.Locator(".mud-menu-item", new PageLocatorOptions { HasText = "Forlad gruppen" });
	private ILocator LeaveDialog => page.GetByRole(AriaRole.Dialog);

	public async Task NavigateToAsync(string baseUrl, string groupName)
	{
		await page.GotoAsync($"{baseUrl}/groups/{Uri.EscapeDataString(groupName)}");
		await page.WaitForBlazorAsync();
	}

	public ILocator Heading(string groupName) =>
		page.GetByRole(AriaRole.Heading, new PageGetByRoleOptions { Name = groupName, Exact = true });

	/// <summary>
	/// Creates an invite link as an admin and returns its path, such as "/invite/abc".
	/// </summary>
	public async Task<string> CreateInviteLinkAsync()
	{
		await MenuButton.ClickAsync();
		await page.Locator(".mud-menu-item", new PageLocatorOptions { HasText = "Del invitation" }).ClickAsync();
		await Button("Lav invitation").ClickAsync();
		var url = await page.GetByLabel("Link til invitation").InputValueAsync();
		return new Uri(url).AbsolutePath;
	}

	/// <summary>
	/// Call it while the invite link is shown.
	/// </summary>
	public async Task RevokeInviteLinkAsync()
	{
		await Button("Luk invitationen").ClickAsync();
		await page.GetByRole(AriaRole.Dialog).Filter(new LocatorFilterOptions { HasText = "Luk invitationen?" })
			.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Luk invitationen", Exact = true }).ClickAsync();
	}

	public Task<IDownload> DownloadQrCodeAsync() => page.RunAndWaitForDownloadAsync(
		() => page.GetByText("Hent QR-kode").ClickAsync());

	/// <summary>
	/// Invites someone who already has a user.
	/// </summary>
	public async Task InviteAsync(string displayName)
	{
		await Button("Invitér").ClickAsync();
		var dialog = page.GetByRole(AriaRole.Dialog);
		await dialog.GetByLabel("Søg efter navn").FillAsync(displayName);
		await dialog.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = displayName }).First.ClickAsync();
		await dialog.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Invitér", Exact = true }).ClickAsync();
		await dialog.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Detached });
	}

	/// <summary>
	/// The first message to a group. After that, the button opens the chat instead.
	/// </summary>
	public async Task WriteToGroupAsync(string message)
	{
		await WriteToGroupButton.ClickAsync();
		var dialog = page.GetByRole(AriaRole.Dialog);
		await dialog.GetByLabel("Besked").FillAsync(message);
		await dialog.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Send", Exact = true }).ClickAsync();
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
