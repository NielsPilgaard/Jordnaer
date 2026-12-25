using Jordnaer.E2E.Tests.Infrastructure;
using Jordnaer.E2E.Tests.PageObjects;
using Microsoft.Playwright;
using Microsoft.Playwright.NUnit;
using NUnit.Framework;

namespace Jordnaer.E2E.Tests;

/// <summary>
/// Leaflet is loaded when a map is first shown. These tests move between pages without reloading the document.
/// </summary>
[Parallelizable(ParallelScope.None)]
[TestFixture]
[Category(nameof(TestCategory.UI))]
public class LazyMapTests : PlaywrightTest
{
	// Longer than a fast connection needs, so the map component has to wait
	private const int SlowLoadMilliseconds = 3_000;

	private IPage _page = null!;
	private GroupSearchPage _groupSearchPage = null!;

	[SetUp]
	public async Task OpenContactPage()
	{
		_page = await SetUpFixture.Browser.NewPageAsync();
		_groupSearchPage = _page.CreateGroupSearchPage();

		await _groupSearchPage.NavigateToContactAsync(SetUpFixture.BaseUrl);
		Assert.That(await _groupSearchPage.IsLeafletLoadedAsync(), Is.False);
	}

	[TearDown]
	public Task ClosePage() => _page.CloseAsync();

	[Test]
	public async Task Group_Markers_Are_Shown_When_Leaflet_Loads_Slowly()
	{
		await DelayLeafletAsync();

		await _groupSearchPage.OpenFromMenuAsync();

		await Expect(_groupSearchPage.FirstGroupMarker).ToBeVisibleAsync(new() { Timeout = 15_000 });
	}

	[Test]
	public async Task Map_Works_When_Visitor_Leaves_While_Leaflet_Loads_And_Returns()
	{
		await DelayLeafletAsync();
		// The first map is still loading when the visitor comes back
		await DelayAsync(GroupSearchPage.MarkerClusterScriptPattern);

		var leafletRequest = _page.WaitForRequestAsync(GroupSearchPage.LeafletScriptPattern);
		await _groupSearchPage.OpenFromMenuAsync();
		await leafletRequest;

		await _groupSearchPage.ReturnToContactAsync();
		await _page.WaitForFunctionAsync("() => typeof L !== 'undefined'");

		await _groupSearchPage.OpenFromMenuAsync();

		await Expect(_groupSearchPage.FirstGroupMarker).ToBeVisibleAsync(new() { Timeout = 15_000 });
	}

	[Test]
	public async Task Map_Is_Loaded_Again_After_Leaflet_Failed_To_Load()
	{
		await _page.RouteAsync(GroupSearchPage.LeafletScriptPattern, route => route.AbortAsync());

		await _groupSearchPage.OpenFromMenuAsync();
		await Expect(_groupSearchPage.MapLoadFailedMessage).ToBeVisibleAsync(new() { Timeout = 15_000 });

		await _page.UnrouteAsync(GroupSearchPage.LeafletScriptPattern);
		await _groupSearchPage.ReturnToContactAsync();
		await _groupSearchPage.OpenFromMenuAsync();

		await Expect(_groupSearchPage.FirstGroupMarker).ToBeVisibleAsync(new() { Timeout = 15_000 });
	}

	private Task DelayLeafletAsync() => DelayAsync(GroupSearchPage.LeafletScriptPattern);

	private async Task DelayAsync(string urlPattern) =>
		await _page.RouteAsync(urlPattern, async route =>
		{
			await Task.Delay(SlowLoadMilliseconds);
			await route.ContinueAsync();
		});
}
