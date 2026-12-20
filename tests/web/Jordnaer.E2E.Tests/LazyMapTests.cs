using Jordnaer.Database;
using Jordnaer.E2E.Tests.Infrastructure;
using Jordnaer.E2E.Tests.PageObjects;
using Jordnaer.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using Microsoft.Playwright.NUnit;
using NetTopologySuite.Geometries;
using NUnit.Framework;
using ZiggyCreatures.Caching.Fusion;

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
	private Guid _groupId;
	private GroupSearchPage _groupSearchPage = null!;

	[SetUp]
	public async Task OpenGroupsPage()
	{
		_groupId = await AddGroupWithZipCodeLocationAsync();

		_page = await SetUpFixture.Browser.NewPageAsync();
		_groupSearchPage = _page.CreateGroupSearchPage();

		await _groupSearchPage.NavigateToGroupsAsync(SetUpFixture.BaseUrl);
		Assert.That(await _groupSearchPage.IsLeafletLoadedAsync(), Is.False);
	}

	[TearDown]
	public async Task CleanUp()
	{
		await _page.CloseAsync();

		var contextFactory = SetUpFixture.Services.GetRequiredService<IDbContextFactory<JordnaerDbContext>>();
		await using var context = await contextFactory.CreateDbContextAsync();
		await context.Groups.Where(group => group.Id == _groupId).ExecuteDeleteAsync();

		await SetUpFixture.Services.GetRequiredService<IFusionCache>().ClearAsync();
	}

	[Test]
	public async Task Group_Markers_Are_Shown_When_Leaflet_Loads_Slowly()
	{
		await DelayLeafletAsync();

		await _groupSearchPage.OpenFromGroupsAsync();

		await Expect(_groupSearchPage.FirstGroupMarker).ToBeVisibleAsync(new() { Timeout = 15_000 });
	}

	[Test]
	public async Task Map_Works_When_Visitor_Leaves_While_Leaflet_Loads_And_Returns()
	{
		await DelayLeafletAsync();
		// The first map is still loading when the visitor comes back
		await DelayAsync(GroupSearchPage.MarkerClusterScriptPattern);

		var leafletRequest = _page.WaitForRequestAsync(GroupSearchPage.LeafletScriptPattern);
		await _groupSearchPage.OpenFromGroupsAsync();
		await leafletRequest;

		await _groupSearchPage.ReturnToGroupsAsync();
		await _page.WaitForFunctionAsync("() => typeof L !== 'undefined'");

		await _groupSearchPage.OpenFromGroupsAsync();

		await Expect(_groupSearchPage.FirstGroupMarker).ToBeVisibleAsync(new() { Timeout = 15_000 });
	}

	[Test]
	public async Task Map_Is_Loaded_Again_After_Leaflet_Failed_To_Load()
	{
		await _page.RouteAsync(GroupSearchPage.LeafletScriptPattern, route => route.AbortAsync());

		await _groupSearchPage.OpenFromGroupsAsync();
		await Expect(_groupSearchPage.MapLoadFailedMessage).ToBeVisibleAsync(new() { Timeout = 15_000 });

		await _page.UnrouteAsync(GroupSearchPage.LeafletScriptPattern);
		await _groupSearchPage.ReturnToGroupsAsync();
		await _groupSearchPage.OpenFromGroupsAsync();

		await Expect(_groupSearchPage.FirstGroupMarker).ToBeVisibleAsync(new() { Timeout = 15_000 });
	}

	private Task DelayLeafletAsync() => DelayAsync(GroupSearchPage.LeafletScriptPattern);

	private async Task DelayAsync(string urlPattern) =>
		await _page.RouteAsync(urlPattern, async route =>
		{
			await Task.Delay(SlowLoadMilliseconds);
			await route.ContinueAsync();
		});

	private static async Task<Guid> AddGroupWithZipCodeLocationAsync()
	{
		var contextFactory = SetUpFixture.Services.GetRequiredService<IDbContextFactory<JordnaerDbContext>>();
		await using var context = await contextFactory.CreateDbContextAsync();

		var groupId = Guid.NewGuid();
		context.Groups.Add(new Group
		{
			Id = groupId,
			Name = $"Kort-{groupId:N}",
			ShortDescription = "Vi leger sammen",
			ZipCode = 8240,
			City = "Risskov",
			ZipCodeLocation = new Point(10.23, 56.19) { SRID = 4326 },
			CreatedUtc = DateTime.UtcNow
		});
		await context.SaveChangesAsync();

		// The unfiltered search is cached
		await SetUpFixture.Services.GetRequiredService<IFusionCache>().ClearAsync();

		return groupId;
	}
}
