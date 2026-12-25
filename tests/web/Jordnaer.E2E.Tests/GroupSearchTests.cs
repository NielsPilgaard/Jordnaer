using System.Text.Json;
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
		await page.GotoAsync($"{SetUpFixture.BaseUrl}/groups/discover?postnummer=8000", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
		var zipCode = page.GetByLabel("Område");
		await Expect(zipCode).ToHaveValueAsync("8000 Aarhus C");

		await zipCode.FillAsync("5000");
		await page.GetByText("5000 Odense C").ClickAsync();
		await Expect(page).ToHaveURLAsync($"{SetUpFixture.BaseUrl}/groups/discover?postnummer=5000");

		await page.Locator("a[href='/contact']").First.ClickAsync();
		await Expect(page).ToHaveURLAsync($"{SetUpFixture.BaseUrl}/contact");
		await page.GoBackAsync();

		await Expect(zipCode).ToHaveValueAsync("5000 Odense C");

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
		await page.GotoAsync($"{SetUpFixture.BaseUrl}/groups/discover?postnummer=8240", new PageGotoOptions { WaitUntil = WaitUntilState.Load });
		await page.WaitForFunctionAsync("window.blazorIsStarting");

		await page.Locator("a.search-card").Filter(new LocatorFilterOptions { HasText = E2eWebApplicationFactory.SeededGroupName }).ClickAsync();
		var groupHeading = page.GetByRole(AriaRole.Heading, new PageGetByRoleOptions { Level = 1, Name = E2eWebApplicationFactory.SeededGroupName });
		await Expect(groupHeading).ToBeVisibleAsync();
		await page.WaitForFunctionAsync("window.blazorIsStarting");
		await page.EvaluateAsync("window.finishBlazorStart()");

		// Only shown once Blazor has started
		await Expect(page.Locator(".cookie-notice")).ToBeVisibleAsync(new() { Timeout = 15_000 });
		await Expect(groupHeading).ToBeVisibleAsync();
		await Expect(page.Locator("a.search-card")).ToHaveCountAsync(0);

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
		await page.GotoAsync($"{SetUpFixture.BaseUrl}/groups/discover?postnummer=8000", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
		await page.Locator(".leaflet-container").WaitForAsync();

		var map = await page.EvaluateAsync<JsonElement>("leafletInterop.getMapState(document.querySelector('.leaflet-container').id)");

		Assert.Multiple(() =>
		{
			Assert.That(map.GetProperty("latitude").GetDouble(), Is.EqualTo(56.15).Within(0.05));
			Assert.That(map.GetProperty("longitude").GetDouble(), Is.EqualTo(10.28).Within(0.05));
			Assert.That(map.GetProperty("zoom").GetInt32(), Is.EqualTo(10));
		});

		await page.CloseAsync();
	}

	[Test]
	public async Task Unknown_Zip_Code_Shows_A_Message_Until_A_Known_One_Is_Chosen()
	{
		var page = await SetUpFixture.Browser.NewPageAsync();
		await page.GotoAsync($"{SetUpFixture.BaseUrl}/groups/discover?postnummer=9999", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
		var message = page.GetByText("Vi kunne ikke finde det postnummer");
		await Expect(message).ToBeVisibleAsync();

		await page.GetByLabel("Område").FillAsync("8000");
		await page.GetByText("8000 Aarhus C").ClickAsync();

		await Expect(message).ToHaveCountAsync(0);

		await page.CloseAsync();
	}
}
