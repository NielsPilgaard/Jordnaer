using Jordnaer.E2E.Tests.Infrastructure;
using Microsoft.Playwright;

namespace Jordnaer.E2E.Tests.PageObjects;

/// <summary>
/// Page Object Model for the Posts feed (/posts).
/// Encapsulates selectors and actions to reduce coupling between tests and UI structure.
/// </summary>
public class PostPage(IPage page)
{
	private const string PageUrl = "/posts";

	// Create post
	private ILocator CreatePostTrigger => page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Skriv et opslag" });
	private ILocator PostTextEditor => page.GetByLabel("Dit opslag");
	private ILocator SubmitPostButton => page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Slå op" });

	// Post feed
	private ILocator PostCards => page.Locator(".post");
	public ILocator WriteToAuthor => page.GetByText("Skriv til");

	// Search
	public ILocator SearchToggle => page.Locator(".post-search-toggle");
	public ILocator Title => page.Locator("#posts-title");

	public ILocator SearchField => page.GetByLabel("Ord i opslaget");

	public Task SearchForAsync(string words) => SearchField.FillAsync(words);

	public ILocator CategoryFilter(string category) =>
		page.Locator(".post-search").GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = category });

	public Task ResetAsync() => page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Vis alle opslag" }).ClickAsync();

	public async Task NavigateAsync(string baseUrl)
	{
		await page.GotoAsync($"{baseUrl}{PageUrl}");
		await page.WaitForBlazorAsync();
	}

	public async Task ExpandCreateFormAsync()
	{
		await CreatePostTrigger.ClickAsync();
		await PostTextEditor.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
	}

	public async Task FillPostContentAsync(string content)
	{
		await PostTextEditor.ClickAsync();
		await PostTextEditor.FillAsync(content);
	}

	public async Task SubmitPostAsync()
	{
		await SubmitPostButton.ClickAsync();
		await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
	}

	public async Task CreatePostAsync(string content)
	{
		await ExpandCreateFormAsync();
		await FillPostContentAsync(content);
		await SubmitPostAsync();
	}

	public async Task DeletePostAsync(string postContent)
	{
		// Find the post card containing the content
		var postCard = GetPostWithContent(postContent);
		await postCard.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });

		// Click the "Flere muligheder" button (three dots) - MudMenu renders aria-label on wrapper div, button is inside it
		var moreOptionsButton = postCard.Locator("[aria-label='Flere muligheder'] button");
		await moreOptionsButton.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
		await moreOptionsButton.ClickAsync();

		// Wait for the MudMenu popover/list to appear, then click "Slet"
		// MudBlazor MudMenuItem renders as a <div class="mud-menu-item"> - no role="menuitem" attribute
		var sletMenuItem = page.Locator(".mud-menu-item").Filter(new LocatorFilterOptions { HasText = "Slet" });
		await sletMenuItem.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
		await sletMenuItem.ClickAsync();

		// Confirm deletion scoped to the active dialog
		var dialog = page.Locator("[role='dialog']");
		await dialog.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
		await dialog.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Slet" }).ClickAsync();
		await postCard.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Detached });
	}

	public async Task EditPostAsync(string postContent, string newContent)
	{
		await GetPostWithContent(postContent).Locator("[aria-label='Flere muligheder'] button").ClickAsync();
		await page.Locator(".mud-menu-item").Filter(new LocatorFilterOptions { HasText = "Redigér" }).ClickAsync();

		var dialog = page.Locator("[role='dialog']");
		// The dialog takes the focus shortly after it opens. Text that is being filled in at that moment is lost.
		await page.Locator(".mud-dialog-container :focus").WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Attached });
		await dialog.GetByLabel("Tekst").FillAsync(newContent);
		await dialog.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Gem" }).ClickAsync();
		await dialog.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Detached });
	}

	public ILocator GetPostWithContent(string content) =>
		PostCards.Filter(new LocatorFilterOptions { HasText = content }).First;

	public ILocator GetPostCards() => PostCards;
}
