using Jordnaer.E2E.Tests.Infrastructure;
using Microsoft.Playwright;
using Microsoft.Playwright.NUnit;
using NUnit.Framework;

namespace Jordnaer.E2E.Tests;

[Parallelizable(ParallelScope.All)]
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
[TestFixture]
[Category(nameof(TestCategory.UI))]
public class GroupSearchTests : PlaywrightTest
{
	[Test]
	public async Task Chosen_Zip_Code_Is_Kept_In_The_Url_And_After_Going_Back()
	{
		var page = await SetUpFixture.Browser.NewPageAsync();
		var searchPage = page.CreateGroupSearchPage();
		await searchPage.NavigateAsync(SetUpFixture.BaseUrl, "8000");
		await Expect(searchPage.ZipCode).ToHaveValueAsync("8000 Aarhus C");

		await searchPage.ChooseZipCodeAsync("5000 Odense C");

		await page.Locator("a[href='/contact']").First.ClickAsync();
		await Expect(page).ToHaveURLAsync($"{SetUpFixture.BaseUrl}/contact");
		await page.GoBackAsync();

		await Expect(searchPage.ZipCode).ToHaveValueAsync("5000 Odense C");

		await page.CloseAsync();
	}

	/// <summary>
	/// On a slow phone the page can be used for seconds before Blazor has started.
	/// </summary>
	[Test]
	public async Task Group_Opened_Before_Blazor_Has_Started_Stays_Open()
	{
		var page = await SetUpFixture.Browser.NewPageAsync();
		await page.AddInitScriptAsync(HoldBackBlazorStart);
		await page.GotoAsync($"{SetUpFixture.BaseUrl}/groups?postnummer=8240", new PageGotoOptions { WaitUntil = WaitUntilState.Load });
		await page.WaitForFunctionAsync("window.blazorIsStarting");

		await page.CreateGroupSearchPage().GetGroupCard(E2eWebApplicationFactory.SeededGroupName).ClickAsync();
		var groupHeading = page.GetByRole(AriaRole.Heading, new PageGetByRoleOptions { Level = 1, Name = E2eWebApplicationFactory.SeededGroupName });
		await Expect(groupHeading).ToBeVisibleAsync();
		await page.WaitForFunctionAsync("window.blazorIsStarting");
		await page.EvaluateAsync("window.finishBlazorStart()");

		// Only shown once Blazor has started
		await Expect(page.Locator(".cookie-notice")).ToBeVisibleAsync(new() { Timeout = 15_000 });
		await Expect(groupHeading).ToBeVisibleAsync();
		await Expect(page.CreateGroupSearchPage().GroupCards).ToHaveCountAsync(0);

		await page.CloseAsync();
	}

	/// <summary>
	/// Blazor tells the server which page is open when it starts, and only follows later changes once the server has answered.
	/// This holds that answer back. The first message in each direction only agrees on the protocol.
	/// </summary>
	private const string HoldBackBlazorStart = """
		const released = new Promise(resolve => window.finishBlazorStart = resolve);
		window.WebSocket = class extends WebSocket {
			#sent = 0;
			#received = 0;
			send(data) {
				super.send(data);
				window.blazorIsStarting = ++this.#sent > 1;
			}
			set onmessage(handler) {
				super.onmessage = message => ++this.#received > 1 ? released.then(() => handler(message)) : handler(message);
			}
		};
		""";

	[Test]
	public async Task Map_Is_Centered_On_The_Zip_Code()
	{
		var page = await SetUpFixture.Browser.NewPageAsync();
		var searchPage = page.CreateGroupSearchPage();
		await searchPage.NavigateAsync(SetUpFixture.BaseUrl, "8000");
		await searchPage.Map.WaitForAsync();

		var (latitude, longitude, zoom) = await searchPage.GetMapViewAsync();

		Assert.Multiple(() =>
		{
			Assert.That(latitude, Is.EqualTo(56.15).Within(0.05));
			Assert.That(longitude, Is.EqualTo(10.28).Within(0.05));
			Assert.That(zoom, Is.EqualTo(10));
		});

		await page.CloseAsync();
	}

	[Test]
	public async Task Phone_Map_Follows_A_Zip_Code_Chosen_After_The_Earlier_Map_Was_Left()
	{
		var page = await NewPhonePageAsync();
		var searchPage = page.CreateGroupSearchPage();
		await searchPage.NavigateAsync(SetUpFixture.BaseUrl, "8000");
		await searchPage.ShowMapAsync();
		await Expect(searchPage.FirstGroupMarker).ToBeVisibleAsync(new() { Timeout = 15_000 });

		await searchPage.FollowLinkAsync("/contact");
		await Expect(page).ToHaveURLAsync($"{SetUpFixture.BaseUrl}/contact");
		await page.GoBackAsync();
		await Expect(searchPage.ZipCode).ToHaveValueAsync("8000 Aarhus C");
		await searchPage.ChooseZipCodeAsync("5000 Odense C");
		await searchPage.ShowMapAsync();

		await Expect(searchPage.Map).ToBeVisibleAsync(new() { Timeout = 15_000 });
		// The pins are added after the map has been centered
		await page.WaitForFunctionAsync("Object.values(leafletInterop.maps).some(map => map.markerClusterGroup)");
		var (latitude, longitude, _) = await searchPage.GetMapViewAsync();
		Assert.Multiple(() =>
		{
			Assert.That(latitude, Is.EqualTo(55.4).Within(0.1));
			Assert.That(longitude, Is.EqualTo(10.4).Within(0.1));
		});

		await page.CloseAsync();
	}

	[TestCase("/groups/discover?postnummer=8000", "/groups?postnummer=8000")]
	[TestCase("/groups/my-groups", "/groups")]
	public async Task Link_To_An_Old_Group_Page_Opens_The_New_One_Without_Reloading(string oldPath, string newPath)
	{
		var page = await SetUpFixture.Browser.NewPageAsync();
		var searchPage = page.CreateGroupSearchPage();
		await searchPage.NavigateToContactAsync(SetUpFixture.BaseUrl);
		await page.EvaluateAsync("window.isSameDocument = true");

		await searchPage.FollowLinkAsync(oldPath);

		await Expect(page).ToHaveURLAsync($"{SetUpFixture.BaseUrl}{newPath}");
		await Expect(searchPage.ZipCode).ToBeVisibleAsync();
		Assert.That(await page.EvaluateAsync<bool>("window.isSameDocument === true"));

		await page.CloseAsync();
	}

	[Test]
	public async Task Unknown_Zip_Code_Shows_A_Message_Until_A_Known_One_Is_Chosen()
	{
		var page = await SetUpFixture.Browser.NewPageAsync();
		await page.GotoAsync($"{SetUpFixture.BaseUrl}/groups?postnummer=9999", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
		var searchPage = page.CreateGroupSearchPage();
		await Expect(searchPage.UnknownZipCodeMessage).ToBeVisibleAsync();

		await searchPage.ChooseZipCodeAsync("8000 Aarhus C");

		await Expect(searchPage.UnknownZipCodeMessage).ToHaveCountAsync(0);

		await page.CloseAsync();
	}

	[Test]
	public async Task Search_Updates_While_Typing_And_Can_Be_Reset()
	{
		var page = await SetUpFixture.Browser.NewPageAsync();
		var searchPage = page.CreateGroupSearchPage();
		await searchPage.NavigateAsync(SetUpFixture.BaseUrl);
		var group = searchPage.GetGroupCard(E2eWebApplicationFactory.SeededGroupName);
		await Expect(group).ToBeVisibleAsync();

		await searchPage.Name.PressSequentiallyAsync("findes ikke");
		await Expect(searchPage.NoGroupsMessage).ToBeVisibleAsync();
		await Expect(group).ToHaveCountAsync(0);

		await searchPage.ResetButton.ClickAsync();
		await Expect(group).ToBeVisibleAsync();
		await Expect(searchPage.Name).ToHaveValueAsync("");

		await page.CloseAsync();
	}

	[Test]
	public async Task Phone_Loads_The_Map_When_The_Visitor_Asks_For_It()
	{
		var page = await NewPhonePageAsync();
		var searchPage = page.CreateGroupSearchPage();
		await searchPage.NavigateAsync(SetUpFixture.BaseUrl);
		var card = searchPage.GroupCards.First;
		await Expect(card).ToBeVisibleAsync();
		await Expect(searchPage.Map).ToHaveCountAsync(0);

		await searchPage.ShowMapAsync();

		await Expect(searchPage.FirstGroupMarker).ToBeVisibleAsync(new() { Timeout = 15_000 });
		await Expect(card).ToBeHiddenAsync();

		await page.CloseAsync();
	}

	[Test]
	public async Task Card_In_Use_Highlights_Its_Pin()
	{
		var page = await SetUpFixture.Browser.NewPageAsync();
		var searchPage = page.CreateGroupSearchPage();
		await searchPage.NavigateAsync(SetUpFixture.BaseUrl, "8240");
		await Expect(searchPage.FirstGroupMarker).ToBeVisibleAsync(new() { Timeout = 15_000 });
		var card = searchPage.GetGroupCard(E2eWebApplicationFactory.SeededGroupName);

		await card.FocusAsync();
		await Expect(searchPage.HighlightedPins).ToHaveCountAsync(1);

		// It still has the focus after the mouse has left
		await card.HoverAsync();
		await searchPage.Name.HoverAsync();
		await Expect(searchPage.HighlightedPins).ToHaveCountAsync(1);

		await searchPage.Name.FocusAsync();
		await Expect(searchPage.HighlightedPins).ToHaveCountAsync(0);

		await page.CloseAsync();
	}

	[Test]
	public async Task Card_In_Use_Highlights_Its_Pin_After_A_Search_Has_Replaced_The_Pins()
	{
		var page = await SetUpFixture.Browser.NewPageAsync();
		var searchPage = page.CreateGroupSearchPage();
		await searchPage.NavigateAsync(SetUpFixture.BaseUrl, "8240");
		await Expect(searchPage.FirstGroupMarker).ToBeVisibleAsync(new() { Timeout = 15_000 });
		await page.EvaluateAsync("window.oldPins = Object.values(leafletInterop.maps)[0].markerClusterGroup");

		// The search starts a moment after the last key, when the card has the focus
		await searchPage.Name.FillAsync(E2eWebApplicationFactory.SeededGroupName);
		await searchPage.GetGroupCard(E2eWebApplicationFactory.SeededGroupName).FocusAsync();
		await page.WaitForFunctionAsync("Object.values(leafletInterop.maps)[0].markerClusterGroup !== window.oldPins");

		await Expect(searchPage.HighlightedPins).ToHaveCountAsync(1);

		await page.CloseAsync();
	}

	private static Task<IPage> NewPhonePageAsync() => SetUpFixture.Browser.NewPageAsync(new BrowserNewPageOptions
	{
		ViewportSize = new ViewportSize { Width = 390, Height = 844 }
	});
}
