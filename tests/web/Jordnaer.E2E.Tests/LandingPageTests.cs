using Jordnaer.E2E.Tests.Infrastructure;
using Jordnaer.E2E.Tests.PageObjects;
using Microsoft.Playwright;
using Microsoft.Playwright.NUnit;
using NUnit.Framework;

namespace Jordnaer.E2E.Tests;

[Parallelizable(ParallelScope.All)]
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
[TestFixture]
[Category(nameof(TestCategory.UI))]
public class LandingPageTests : PlaywrightTest
{
	private IPage _page = null!;
	private LandingPage _landingPage = null!;

	[SetUp]
	public async Task CreatePage()
	{
		// Logged out, since logged-in users see their dashboard instead
		_page = await SetUpFixture.Browser.NewPageAsync();
		_landingPage = _page.CreateLandingPage();
	}

	[TearDown]
	public Task ClosePage() => _page.CloseAsync();

	private Task ReturnGroupsAsync(int status, string json) =>
		_page.RouteAsync("**/landing-page/groups", route => route.FulfillAsync(new RouteFulfillOptions
		{
			Status = status,
			ContentType = "application/json",
			Body = json
		}));

	private ILocator BlazorScript => _page.Locator("script[src*='blazor.web']");

	[Test]
	public async Task Zip_Code_And_One_Click_Shows_The_Nearest_Groups()
	{
		await _landingPage.NavigateAsync(SetUpFixture.BaseUrl);

		await _landingPage.ZipCode.FillAsync("8000");
		await _landingPage.FindGroupsButton.ClickAsync();

		await Expect(_page).ToHaveURLAsync($"{SetUpFixture.BaseUrl}/groups?postnummer=8000");
		await Expect(_page.CreateGroupSearchPage().ZipCode).ToHaveValueAsync("8000 Aarhus C");
	}

	[Test]
	public async Task Empty_Zip_Code_Shows_All_Groups_And_A_Message()
	{
		await _landingPage.NavigateAsync(SetUpFixture.BaseUrl);

		await _landingPage.FindGroupsButton.ClickAsync();

		await Expect(_page.GetByText("Skriv dit postnummer")).ToBeVisibleAsync();
	}

	[Test]
	public async Task Find_Groups_Button_Is_Busy_Until_The_Visitor_Comes_Back()
	{
		await _landingPage.NavigateAsync(SetUpFixture.BaseUrl);
		// Playwright can't look at a page that is waiting for the next one
		await _page.EvaluateAsync("addEventListener('submit', event => event.preventDefault())");

		await _landingPage.FindGroupsButton.ClickAsync();
		await Expect(_landingPage.FindGroupsButton).ToHaveAttributeAsync("aria-busy", "true");

		// What the browser does when the back button restores the page
		await _page.EvaluateAsync("dispatchEvent(new PageTransitionEvent('pageshow', { persisted: true }))");
		await Expect(_landingPage.FindGroupsButton).Not.ToHaveAttributeAsync("aria-busy", "true");
	}

	[Test]
	public async Task Groups_Are_Shown_With_Links_And_Without_Interpreting_Their_Names_As_Html()
	{
		await ReturnGroupsAsync(200, """
			[
				{ "name": "Leg & <b>læring</b>", "pictureUrl": null, "location": "8000 Aarhus C", "memberCount": "12 medlemmer" },
				{ "name": "Skovgruppen", "pictureUrl": "/findes-ikke.png", "location": null, "memberCount": "1 medlem" }
			]
			""");

		await _landingPage.NavigateAsync(SetUpFixture.BaseUrl);

		await Expect(_landingPage.GroupCards).ToHaveCountAsync(2);
		var first = _landingPage.GroupCards.First;
		await Expect(first).ToContainTextAsync("Leg & <b>læring</b>");
		await Expect(first).ToContainTextAsync("8000 Aarhus C");
		await Expect(first).ToContainTextAsync("12 medlemmer");
		await Expect(first).ToHaveAttributeAsync("href", $"/groups/{Uri.EscapeDataString("Leg & <b>læring</b>")}");

		// The initial shows when the picture can't be loaded
		await _landingPage.GroupCards.Last.ScrollIntoViewIfNeededAsync();
		await Expect(_landingPage.GroupCards.Last.Locator("img")).ToHaveCountAsync(0);
	}

	[TestCase(200, "[]")]
	[TestCase(500, "")]
	[TestCase(200, "not json")]
	public async Task Groups_Are_Hidden_When_There_Are_None_Or_The_Call_Fails(int status, string body)
	{
		await ReturnGroupsAsync(status, body);

		await _landingPage.NavigateAsync(SetUpFixture.BaseUrl);

		await Expect(_landingPage.Groups).ToBeHiddenAsync();
		await Expect(_landingPage.FindGroupsButton).ToBeVisibleAsync();
	}

	[TestCase(360, 640)]
	[TestCase(390, 844)]
	[TestCase(1280, 800)]
	public async Task Main_Button_Is_Not_Covered_And_The_Page_Does_Not_Scroll_Sideways(int width, int height)
	{
		await _page.SetViewportSizeAsync(width, height);
		await _landingPage.NavigateAsync(SetUpFixture.BaseUrl);

		var button = (await _landingPage.FindGroupsButton.BoundingBoxAsync())!;
		var hero = (await _landingPage.Hero.BoundingBoxAsync())!;
		var notice = (await _landingPage.CookieNotice.BoundingBoxAsync())!;

		Assert.That(button.Y + button.Height, Is.LessThan(notice.Y));
		if (height >= 800)
		{
			Assert.That(hero.Y + hero.Height, Is.LessThan(notice.Y), "nothing may cover the top section");
		}

		Assert.That(await _page.EvaluateAsync<int>("document.documentElement.scrollWidth - innerWidth"), Is.Zero);
	}

	[TestCase("Opret konto", "/Account/Register")]
	[TestCase("Opslag", "/posts")]
	[TestCase("Grupper", "/groups")]
	public async Task Menu_Link_Opens_The_Page(string linkText, string path)
	{
		await _landingPage.NavigateAsync(SetUpFixture.BaseUrl);

		await _landingPage.GetMenuLink(linkText).ClickAsync();

		await Expect(_page).ToHaveURLAsync($"{SetUpFixture.BaseUrl}{path}");
	}

	[Test]
	[TestCase("Om")]
	[TestCase("Privatlivspolitik")]
	[TestCase("Servicevilkår")]
	[TestCase("Kontakt")]
	[TestCase("Partnere")]
	[TestCase("Drift")]
	public async Task When_User_Is_On_The_LandingPage_Footer_Links_Should_Be_Visible_At_Very_The_Bottom(
		string linkText)
	{
		await _landingPage.NavigateAsync(SetUpFixture.BaseUrl);

		await Expect(_landingPage.GetFooterLink(linkText)).ToBeVisibleAsync();
	}

	[Test]
	public async Task Home_Link_On_A_Blazor_Page_Opens_The_Static_Page()
	{
		await _page.GotoAsync($"{SetUpFixture.BaseUrl}/contact", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });

		await _page.GetByRole(AriaRole.Link, new PageGetByRoleOptions { Name = "Hjem" }).First.ClickAsync();

		await Expect(_landingPage.FindGroupsButton).ToBeVisibleAsync();
		await Expect(_page).ToHaveURLAsync($"{SetUpFixture.BaseUrl}/");
		await Expect(BlazorScript).ToHaveCountAsync(0);
	}

	[Test]
	public async Task Same_Url_Shows_The_Dashboard_After_Login_And_The_Landing_Page_After_Logout()
	{
		var dashboard = _page.GetByText("Velkommen tilbage");
		await _landingPage.NavigateAsync(SetUpFixture.BaseUrl);

		for (var i = 0; i < 2; i++)
		{
			await _landingPage.GetMainLink("Log ind").ClickAsync();
			await _page.CreateLoginPage().LoginAsync(E2eWebApplicationFactory.UserBEmail, E2eWebApplicationFactory.UserBPassword);
			await Expect(dashboard).ToBeVisibleAsync();
			await Expect(_landingPage.FindGroupsButton).ToHaveCountAsync(0);

			await _page.GotoAsync($"{SetUpFixture.BaseUrl}/Account/Logout");
			await Expect(_landingPage.FindGroupsButton).ToBeVisibleAsync();
			await Expect(dashboard).ToHaveCountAsync(0);
		}
	}
}
