using System.Text.RegularExpressions;
using Jordnaer.E2E.Tests.Infrastructure;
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

	// A group on its own, or a cluster of groups
	public ILocator FirstGroupMarker => page.Locator(".leaflet-marker-icon").First;

	public ILocator MapLoadFailedMessage => page.GetByText("Kortet kunne ikke indlæses.");

	/// <summary>
	/// Opens a page without a map.
	/// </summary>
	public async Task NavigateToContactAsync(string baseUrl)
	{
		await page.GotoAsync($"{baseUrl}/contact");
		await page.WaitForBlazorAsync();
	}

	/// <summary>
	/// Opens the search page through Blazor, without reloading the document.
	/// </summary>
	public async Task OpenFromMenuAsync()
	{
		await page.Locator("a[href='/groups']:visible").First.ClickAsync();
		await Assertions.Expect(page).ToHaveURLAsync(new Regex("/groups/discover$"));
	}

	/// <summary>
	/// Leaves the search page through Blazor, without reloading the document.
	/// </summary>
	public async Task ReturnToContactAsync()
	{
		await page.Locator("a[href='/contact']:visible").First.ClickAsync();
		await Assertions.Expect(page).ToHaveURLAsync(new Regex("/contact$"));
	}

	public async Task<bool> IsLeafletLoadedAsync() =>
		await page.EvaluateAsync<bool>("() => typeof L !== 'undefined'");
}
