using System.Diagnostics.Metrics;
using Jordnaer.E2E.Tests.Infrastructure;
using Microsoft.Playwright;
using Microsoft.Playwright.NUnit;
using NUnit.Framework;

namespace Jordnaer.E2E.Tests;

/// <summary>
/// Counts visits on the server, so no other tests may run at the same time.
/// </summary>
[Parallelizable(ParallelScope.None)]
[TestFixture]
[Category(nameof(TestCategory.UI))]
public class VisitTests : PlaywrightTest
{
	private MeterListener _listener = null!;
	private IPage _page = null!;
	private int _visits;

	[OneTimeSetUp]
	public void SkipWhenAppRunsInAContainer()
	{
		if (TestConfiguration.Values.Image is not null)
		{
			Assert.Ignore("The counter can only be read from the same process.");
		}
	}

	[SetUp]
	public async Task StartCounting()
	{
		_page = await SetUpFixture.Browser.NewPageAsync();

		_visits = 0;
		_listener = new MeterListener
		{
			InstrumentPublished = (instrument, listener) =>
			{
				if (instrument.Name == "jordnaer_visits_total")
				{
					listener.EnableMeasurementEvents(instrument);
				}
			}
		};
		_listener.SetMeasurementEventCallback<int>((_, measurement, _, _) => Interlocked.Add(ref _visits, measurement));
		_listener.Start();
	}

	[TearDown]
	public async Task StopCounting()
	{
		_listener.Dispose();
		await _page.CloseAsync();
	}

	private Task OpenAsync(string path) =>
		_page.GotoAsync($"{SetUpFixture.BaseUrl}{path}", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });

	[Test]
	public async Task Visitor_Is_Counted_Once_While_Moving_Between_Static_And_Blazor_Pages()
	{
		await OpenAsync("/");
		Assert.That(() => _visits, Is.EqualTo(1).After(5_000, 50));

		// Static to Blazor
		await _page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Find grupper" }).ClickAsync();
		await Expect(_page.Locator(".leaflet-container")).ToBeVisibleAsync();

		// Blazor to static
		await _page.GetByRole(AriaRole.Link, new PageGetByRoleOptions { Name = "Hjem" }).First.ClickAsync();
		await Expect(_page.GetByLabel("Dit postnummer")).ToBeVisibleAsync();
		await _page.WaitForLoadStateAsync(LoadState.NetworkIdle);
		await Task.Delay(500);

		Assert.That(_visits, Is.EqualTo(1));
	}

	[Test]
	public async Task Visitor_Who_Starts_On_A_Blazor_Page_Is_Counted()
	{
		await OpenAsync("/contact");

		Assert.That(() => _visits, Is.EqualTo(1).After(5_000, 50));
	}
}
