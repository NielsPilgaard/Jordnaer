using System.Xml.Linq;
using Jordnaer.E2E.Tests.Infrastructure;
using Microsoft.Playwright;
using Microsoft.Playwright.NUnit;
using NUnit.Framework;

namespace Jordnaer.E2E.Tests;

/// <summary>
/// Runs against the live site after each deploy, so these tests only read public pages, and don't expect specific content.
/// </summary>
[Parallelizable(ParallelScope.All)]
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
[TestFixture]
[Category(nameof(TestCategory.UI))]
[Category(nameof(TestCategory.Smoke))]
public class SmokeTests : PlaywrightTest
{
	private const int MaxPagesFromSitemap = 15;

	private readonly List<string> _errors = [];
	private IPage _page = null!;

	[SetUp]
	public async Task OpenBrowser()
	{
		_page = await SetUpFixture.Browser.NewPageAsync();
		_page.PageError += (_, error) => _errors.Add($"{_page.Url}: {error}");
		_page.Response += (_, response) =>
		{
			if (response.Status >= 400 && response.Url.StartsWith(SetUpFixture.BaseUrl))
			{
				_errors.Add($"{response.Status} {response.Url}");
			}
		};
	}

	[TearDown]
	public async Task CloseBrowser()
	{
		await _page.CloseAsync();
		Assert.That(_errors, Is.Empty);
	}

	/// <summary>
	/// The referrer makes it look like the visitor comes from another page on the site, so tests aren't counted as visits.
	/// </summary>
	private Task<IResponse?> OpenAsync(string path) => _page.GotoAsync($"{SetUpFixture.BaseUrl}{path}", new PageGotoOptions
	{
		WaitUntil = WaitUntilState.NetworkIdle,
		Referer = $"{SetUpFixture.BaseUrl}/about"
	});

	[TestCase("/", "Find andre børnefamilier i nærheden")]
	[TestCase("/about", "Hvad er")]
	[TestCase("/privacy", "Privatlivspolitik")]
	[TestCase("/terms", "Servicevilkår")]
	[TestCase("/operation", "Drift")]
	[TestCase("/how-do-i/delete-my-user", "Slet")]
	public async Task Static_Page_Is_Shown_Without_Blazor(string path, string heading)
	{
		var response = await OpenAsync(path);

		Assert.That(response!.Status, Is.EqualTo(200));
		await Expect(_page.GetByRole(AriaRole.Heading, new PageGetByRoleOptions { Level = 1 })).ToContainTextAsync(heading);
		await Expect(_page.Locator("script[src*='blazor.web']")).ToHaveCountAsync(0);
	}

	[TestCase("/groups")]
	[TestCase("/posts")]
	[TestCase("/contact")]
	[TestCase("/partnere")]
	public async Task Blazor_Page_Becomes_Interactive(string path)
	{
		await OpenAsync(path);

		// Only shown once Blazor has started
		await Expect(_page.Locator(".cookie-notice")).ToBeVisibleAsync(new() { Timeout = 15_000 });
		await Expect(_page.Locator("#blazor-error-ui")).ToBeHiddenAsync();
	}

	[TestCase("/Account/Login")]
	[TestCase("/Account/Register")]
	public async Task Account_Page_Has_A_Form(string path)
	{
		await OpenAsync(path);

		await Expect(_page.Locator("input[type='password']").First).ToBeVisibleAsync();
	}

	[Test]
	public async Task Visitor_Can_Search_By_Zip_Code_From_The_Landing_Page()
	{
		await OpenAsync("/");
		var landingPage = _page.CreateLandingPage();

		await landingPage.ZipCode.FillAsync("8000");
		await landingPage.FindGroupsButton.ClickAsync();

		await Expect(_page.CreateGroupSearchPage().ZipCode).ToHaveValueAsync("8000 Aarhus C");
		await Expect(_page.CreateGroupSearchPage().FirstGroupMarker).ToBeVisibleAsync(new() { Timeout = 15_000 });
		await Expect(_page.CreateGroupSearchPage().GroupCards.First).ToBeVisibleAsync();
	}

	[Test]
	public async Task Landing_Page_Shows_Groups_That_Can_Be_Opened()
	{
		await OpenAsync("/");
		var card = _page.CreateLandingPage().GroupCards.First;
		var name = await card.Locator("strong").InnerTextAsync();

		await card.ClickAsync();

		await Expect(_page.GetByRole(AriaRole.Heading, new PageGetByRoleOptions { Level = 1 })).ToHaveTextAsync(name);
	}

	[Test]
	public async Task App_And_Its_Database_Are_Healthy()
	{
		var health = await _page.APIRequest.GetAsync($"{SetUpFixture.BaseUrl}/health");

		Assert.That(await health.TextAsync(), Is.EqualTo("Healthy"));
	}

	[Test]
	public async Task Pages_In_The_Sitemap_Exist()
	{
		var sitemap = await _page.APIRequest.GetAsync($"{SetUpFixture.BaseUrl}/sitemap.xml");
		var urls = XDocument.Parse(await sitemap.TextAsync())
							.Descendants()
							.Where(element => element.Name.LocalName == "loc")
							.Select(element => new Uri(element.Value).PathAndQuery)
							.Take(MaxPagesFromSitemap)
							.ToList();

		Assert.That(urls, Does.Contain("/"));
		foreach (var url in urls)
		{
			var response = await _page.APIRequest.GetAsync($"{SetUpFixture.BaseUrl}{url}");
			Assert.That(response.Status, Is.EqualTo(200), url);
		}
	}
}
