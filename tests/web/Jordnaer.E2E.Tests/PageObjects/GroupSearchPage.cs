using System.Text.Json;
using System.Text.RegularExpressions;
using Jordnaer.E2E.Tests.Infrastructure;
using Microsoft.Playwright;

namespace Jordnaer.E2E.Tests.PageObjects;

/// <summary>
/// Page Object Model for the group search page (/groups).
/// Encapsulates selectors and actions to reduce coupling between tests and UI structure.
/// </summary>
public class GroupSearchPage(IPage page)
{
	public const string LeafletScriptPattern = "**/leaflet.js";
	public const string MarkerClusterScriptPattern = "**/leaflet.markercluster.js";

	public ILocator ZipCode => page.GetByLabel("Hvor bor I?");

	public ILocator Name => page.GetByLabel("Søg på gruppenavn");

	public ILocator GroupCards => page.Locator("a.group-card");

	public ILocator NoGroupsMessage => page.GetByText("Ingen grupper passer endnu");

	public ILocator UnknownZipCodeMessage => page.GetByText("Vi kunne ikke finde det postnummer");

	public ILocator ResetButton => page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Nulstil søgning" });

	public ILocator Map => page.Locator(".leaflet-container");

	public ILocator HighlightedPins => page.Locator(".leaflet-marker-icon.highlighted");

	// A group on its own, or a cluster of groups
	public ILocator FirstGroupMarker => page.Locator(".leaflet-marker-icon").First;

	public ILocator MapLoadFailedMessage => page.GetByText("Kortet kunne ikke indlæses.");

	public ILocator GetGroupCard(string name) => GroupCards.Filter(new LocatorFilterOptions { HasText = name });

	public async Task NavigateAsync(string baseUrl, string? zipCode = null)
	{
		await page.GotoAsync($"{baseUrl}/groups{(zipCode is null ? "" : $"?postnummer={zipCode}")}");
		await page.WaitForBlazorAsync();
	}

	/// <param name="zipCode">With the city, e.g. "8000 Aarhus C"</param>
	public async Task ChooseZipCodeAsync(string zipCode)
	{
		await ZipCode.FillAsync(zipCode[..4]);
		await page.Locator(".mud-popover-provider").GetByText(zipCode).ChooseAsync();
		await Assertions.Expect(page).ToHaveURLAsync(new Regex($@"/groups\?postnummer={zipCode[..4]}$"));
	}

	/// <summary>
	/// Shows the map instead of the list on a phone.
	/// </summary>
	public Task ShowMapAsync() =>
		page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Kort", Exact = true }).ClickAsync();

	public async Task<(double Latitude, double Longitude, int Zoom)> GetMapViewAsync()
	{
		var view = await Map.EvaluateAsync<JsonElement>("map => leafletInterop.getMapState(map.id)");
		return (view.GetProperty("latitude").GetDouble(), view.GetProperty("longitude").GetDouble(), view.GetProperty("zoom").GetInt32());
	}

	/// <summary>
	/// Follows a link through Blazor, like one that somebody wrote in a group's description.
	/// </summary>
	public Task FollowLinkAsync(string path) => page.EvaluateAsync("""
		path => {
			const link = document.createElement('a');
			link.href = path;
			document.querySelector('main, body').append(link);
			link.click();
		}
		""", path);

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
		await Assertions.Expect(page).ToHaveURLAsync(new Regex("/groups$"));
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
