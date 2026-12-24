using Jordnaer.E2E.Tests.Infrastructure;
using Microsoft.Playwright;
using Microsoft.Playwright.NUnit;
using NUnit.Framework;

namespace Jordnaer.E2E.Tests;

[Parallelizable(ParallelScope.All)]
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
[TestFixture]
[Category(nameof(TestCategory.UI))]
public class StaticPagesTests : PlaywrightTest
{
	private const string BlazorPage = "/contact";

	private static ILocator Footer(IPage page) => page.GetByRole(AriaRole.Contentinfo);
	private static ILocator BlazorScript(IPage page) => page.Locator("script[src*='blazor.web']");
	private static ILocator StaticCookieNotice(IPage page) => page.Locator("#cookie-notice");
	private static ILocator BlazorCookieNotice(IPage page) => page.Locator(".cookie-notice");

	private static async Task<IPage> OpenAsync(string path)
	{
		// Browser.NewPageAsync gives each test its own local storage
		var page = await SetUpFixture.Browser.NewPageAsync();
		await page.GotoAsync($"{SetUpFixture.BaseUrl}{path}", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
		return page;
	}

	[TestCase("Om", "/about", "Hvad er")]
	[TestCase("Privatlivspolitik", "/privacy", "Privatlivspolitik")]
	[TestCase("Servicevilkår", "/terms", "Servicevilkår")]
	[TestCase("Drift", "/operation", "Drift")]
	public async Task Footer_Link_On_A_Blazor_Page_Opens_The_Static_Page(string linkText, string path, string heading)
	{
		var page = await OpenAsync(BlazorPage);

		await Footer(page).GetByRole(AriaRole.Link, new LocatorGetByRoleOptions { Name = linkText, Exact = true }).ClickAsync();

		await Expect(page).ToHaveURLAsync($"{SetUpFixture.BaseUrl}{path}");
		await Expect(page.GetByRole(AriaRole.Heading, new PageGetByRoleOptions { Level = 1 })).ToContainTextAsync(heading);
		await Expect(BlazorScript(page)).ToHaveCountAsync(0);

		await page.CloseAsync();
	}

	[Test]
	public async Task Links_On_A_Static_Page_Open_Static_And_Blazor_Pages()
	{
		var page = await OpenAsync("/about");

		await Footer(page).GetByRole(AriaRole.Link, new LocatorGetByRoleOptions { Name = "Drift" }).ClickAsync();
		await Expect(page).ToHaveURLAsync($"{SetUpFixture.BaseUrl}/operation");

		await page.GetByRole(AriaRole.Link, new PageGetByRoleOptions { Name = "Opslag" }).ClickAsync();
		await Expect(page).ToHaveURLAsync($"{SetUpFixture.BaseUrl}/posts");
		await Expect(BlazorScript(page)).ToHaveCountAsync(1);

		await page.CloseAsync();
	}

	[Test]
	public async Task Cookie_Notice_Accepted_On_A_Static_Page_Is_Gone_Everywhere()
	{
		var page = await OpenAsync("/about");

		await StaticCookieNotice(page).GetByRole(AriaRole.Button).ClickAsync();
		await Expect(StaticCookieNotice(page)).ToBeHiddenAsync();

		await page.GotoAsync($"{SetUpFixture.BaseUrl}/privacy");
		await Expect(StaticCookieNotice(page)).ToBeHiddenAsync();

		await page.GotoAsync($"{SetUpFixture.BaseUrl}{BlazorPage}", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
		await Expect(BlazorCookieNotice(page)).ToHaveCountAsync(0);

		await page.CloseAsync();
	}

	[Test]
	public async Task Cookie_Notice_Accepted_On_A_Blazor_Page_Is_Gone_On_Static_Pages()
	{
		var page = await OpenAsync(BlazorPage);
		await Expect(BlazorCookieNotice(page).Locator("p")).ToHaveCSSAsync("color", "rgb(255, 255, 255)");
		await BlazorCookieNotice(page).GetByRole(AriaRole.Button).ClickAsync();
		await Expect(BlazorCookieNotice(page)).ToHaveCountAsync(0);

		await page.GotoAsync($"{SetUpFixture.BaseUrl}/about");

		await Expect(page.GetByRole(AriaRole.Heading, new PageGetByRoleOptions { Level = 1 })).ToBeVisibleAsync();
		await Expect(StaticCookieNotice(page)).ToBeHiddenAsync();

		await page.CloseAsync();
	}

	[Test]
	public async Task Visit_Is_Counted_Once_While_Moving_Between_Static_Pages()
	{
		var page = await SetUpFixture.Browser.NewPageAsync();
		var visits = 0;
		page.Request += (_, request) => visits += request.Url.EndsWith("/visits") ? 1 : 0;

		await page.GotoAsync($"{SetUpFixture.BaseUrl}/about", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
		await Footer(page).GetByRole(AriaRole.Link, new LocatorGetByRoleOptions { Name = "Drift" }).ClickAsync();
		await page.WaitForURLAsync("**/operation", new PageWaitForURLOptions { WaitUntil = WaitUntilState.NetworkIdle });

		Assert.That(visits, Is.EqualTo(1));

		await page.CloseAsync();
	}
}
