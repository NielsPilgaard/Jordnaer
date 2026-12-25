using Jordnaer.E2E.Tests.Infrastructure;
using Microsoft.Playwright;

namespace Jordnaer.E2E.Tests.PageObjects;

/// <summary>
/// Page Object Model for the Chat page (/chat)
/// Encapsulates selectors and actions to reduce coupling between tests and UI structure
/// </summary>
public class ChatPage
{
	private readonly IPage _page;
	private const string PageUrl = "/chat";

	public ChatPage(IPage page)
	{
		_page = page;
	}

	// Locators
	private ILocator SearchTextbox => _page.GetByRole(AriaRole.Textbox, new PageGetByRoleOptions { Name = "Start samtale med..." });
	private ILocator MessageInput => _page.Locator("#chat-message-input");
	// The send button is an adornment icon button on the text field - we target it by the parent container
	private ILocator SendButton => _page.Locator("#chat-message-input").Locator("..").GetByRole(AriaRole.Button).Last;

	// Actions
	public async Task NavigateAsync(string baseUrl, string path = PageUrl)
	{
		await _page.GotoAsync($"{baseUrl}{path}");
		await _page.WaitForBlazorAsync();

		// Wait for the MudLoading overlay to disappear - the chat page loads data asynchronously
		// after Blazor interactive rendering initializes, so NetworkIdle alone is insufficient.
		var loadingOverlay = _page.Locator(".mud-overlay");
		try
		{
			await loadingOverlay.WaitForAsync(new LocatorWaitForOptions
			{
				State = WaitForSelectorState.Visible,
				Timeout = 3_000
			});
			// Overlay appeared - now wait for it to go away
			await loadingOverlay.WaitForAsync(new LocatorWaitForOptions
			{
				State = WaitForSelectorState.Hidden,
				Timeout = 15_000
			});
		}
		catch (TimeoutException)
		{
			// Overlay may not appear at all if data loads fast enough
		}

		// Ensure the search box is interactive before returning
		await SearchTextbox.WaitForAsync(new LocatorWaitForOptions
		{
			State = WaitForSelectorState.Visible,
			Timeout = 15_000
		});
	}

	public async Task SearchForUserAsync(string userName)
	{
		await SearchTextbox.FillAsync(userName);
	}

	public async Task SelectUserFromSearchResultsAsync(string userName)
	{
		// Target the clickable MudListItem that contains the user name, not the inner text node.
		// The MudBlazor autocomplete popover renders a <div role="group"> overlay that intercepts pointer
		// events, so ClickAsync() times out. DispatchEventAsync bypasses the interception check.
		var searchResult = _page.Locator(".mud-list-item-clickable", new PageLocatorOptions { HasText = userName }).First;
		await searchResult.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
		await searchResult.DispatchEventAsync("click");

		// The click is lost when the search results are drawn again at the same moment
		try
		{
			await MessageInput.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = 5_000 });
		}
		catch (TimeoutException)
		{
			if (await searchResult.IsVisibleAsync())
			{
				await searchResult.DispatchEventAsync("click");
			}
		}

		// Wait for chat conversation to load
		await MessageInput.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
	}

	public async Task SendMessageAsync(string message)
	{
		await MessageInput.FillAsync(message);
		await DismissPopoverOverlayAsync();
		await SendButton.ClickAsync();
	}

	/// <summary>
	/// The user search autocomplete can leave its popover overlay open after a result is selected
	/// (e.g. a debounced search reopening the menu), which intercepts clicks on the send button.
	/// </summary>
	private async Task DismissPopoverOverlayAsync()
	{
		var popoverOverlay = _page.Locator(".mud-popover-provider .mud-overlay").First;
		try
		{
			await popoverOverlay.WaitForAsync(new LocatorWaitForOptions
			{
				State = WaitForSelectorState.Hidden,
				Timeout = 2_000
			});
		}
		catch (TimeoutException)
		{
			// Clicking the overlay closes the popover it belongs to
			await popoverOverlay.ClickAsync();
			await popoverOverlay.WaitForAsync(new LocatorWaitForOptions
			{
				State = WaitForSelectorState.Hidden,
				Timeout = 5_000
			});
		}
	}

	public ILocator GetMessage(string messageText)
	{
		return _page.GetByRole(AriaRole.Heading, new PageGetByRoleOptions { Name = messageText }).First;
	}

	/// <summary>
	/// Shown when the server has stored the last message.
	/// </summary>
	public ILocator MessageSentMark => _page.GetByTitle("Din besked er blevet sendt");

	public ILocator GetMessageInput() => MessageInput;

	public ILocator GetFooterLink(string linkName)
	{
		return _page.GetByRole(AriaRole.Link, new PageGetByRoleOptions { Name = linkName });
	}
}
