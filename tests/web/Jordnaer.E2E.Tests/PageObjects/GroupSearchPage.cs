using Microsoft.Playwright;

namespace Jordnaer.E2E.Tests.PageObjects;

/// <summary>
/// Page Object Model for the group search page (/groups/discover).
/// Encapsulates selectors and actions to reduce coupling between tests and UI structure.
/// </summary>
public class GroupSearchPage(IPage page)
{
	public const string LeafletScriptPattern = "**/leaflet.js";
	public const string MarkerClusterScriptPattern = "**/leaflet.markercluster.js";

	// On the groups page, which links to the search page
	public ILocator SearchLink => page.Locator("a[href='/groups/discover']").First;

	// A group on its own, or a cluster of groups
	public ILocator FirstGroupMarker => page.Locator(".leaflet-marker-icon").First;

	public ILocator MapLoadFailedMessage => page.GetByText("Kortet kunne ikke indlæses.");

	public async Task NavigateToGroupsAsync(string baseUrl)
	{
		await page.GotoAsync($"{baseUrl}/groups");
		await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
	}

	/// <summary>
	/// Opens the search page through Blazor, without reloading the document.
	/// </summary>
	public async Task OpenFromGroupsAsync() => await SearchLink.ClickAsync();

	/// <summary>
	/// Leaves the search page through Blazor, without reloading the document.
	/// </summary>
	public async Task ReturnToGroupsAsync()
	{
		await page.Locator("a[href='/groups']:visible").First.ClickAsync();
		await SearchLink.WaitForAsync();
	}

	public async Task<bool> IsLeafletLoadedAsync() =>
		await page.EvaluateAsync<bool>("() => typeof L !== 'undefined'");
}
