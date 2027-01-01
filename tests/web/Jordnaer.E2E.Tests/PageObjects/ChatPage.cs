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
	private ILocator MessageInput => _page.GetByRole(AriaRole.Textbox, new PageGetByRoleOptions { Name = "Skriv en besked" });
	private ILocator SendButton => _page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Send besked", Exact = true });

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

	/// <summary>
	/// Goes straight to a chat, which covers the search box on phones.
	/// </summary>
	public async Task OpenChatAsync(string baseUrl, Guid chatId)
	{
		await _page.GotoAsync($"{baseUrl}{PageUrl}/{chatId}");
		await _page.WaitForBlazorAsync();
		await MessageInput.WaitForAsync();
	}

	public async Task SearchForUserAsync(string userName)
	{
		await SearchTextbox.FillAsync(userName);
	}

	/// <summary>
	/// Only looks in the dropdown. The user may also be in the list of chats, and choosing that one
	/// lets the dropdown open on top of the chat afterwards.
	/// </summary>
	public ILocator GetSearchResult(string userName) =>
		_page.Locator(".mud-popover-provider .mud-list-item-clickable", new PageLocatorOptions { HasText = userName }).First;

	public async Task SelectUserFromSearchResultsAsync(string userName)
	{
		await GetSearchResult(userName).ChooseAsync();

		// Wait for chat conversation to load
		await MessageInput.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
	}

	public async Task SendMessageAsync(string message)
	{
		await MessageInput.FillAsync(message);
		await SendButton.ClickAsync();
	}

	public ILocator GetMessage(string messageText)
	{
		return _page.GetByRole(AriaRole.Log).GetByText(messageText);
	}

	/// <summary>
	/// A row in the list of chats.
	/// </summary>
	public ILocator GetThread(string lastMessage) =>
		_page.GetByRole(AriaRole.List, new PageGetByRoleOptions { Name = "Dine samtaler" })
			 .GetByRole(AriaRole.Button)
			 .Filter(new LocatorFilterOptions { HasText = lastMessage });

	/// <summary>
	/// The part that scrolls.
	/// </summary>
	public ILocator Messages => _page.GetByRole(AriaRole.Log);

	public ILocator NewMessagesButton => _page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Nye beskeder" });

	/// <summary>
	/// Shown when there is no connection to the server.
	/// </summary>
	public ILocator NotSentWarning => _page.Locator(".chat-not-sent");

	/// <summary>
	/// Only on phones.
	/// </summary>
	public ILocator BackButton => _page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Tilbage til dine samtaler" });

	/// <summary>
	/// The name of the person you're writing with, above the messages.
	/// </summary>
	public ILocator GetHeader(string name) => _page.GetByRole(AriaRole.Heading, new PageGetByRoleOptions { Name = name });

	public ILocator GetHeaderLink(string name) => GetHeader(name).GetByRole(AriaRole.Link);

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
