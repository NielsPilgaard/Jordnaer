using Jordnaer.E2E.Tests.Infrastructure;
using Microsoft.Playwright;
using NUnit.Framework;
using NUnit.Framework.Interfaces;

[assembly: ScreenshotOnFailure]

namespace Jordnaer.E2E.Tests.Infrastructure;

/// <summary>
/// Saves what the browser shows when a test fails. Tests that run at the same time share the browser, so their pages are saved too.
/// </summary>
[AttributeUsage(AttributeTargets.Assembly)]
public sealed class ScreenshotOnFailureAttribute : Attribute, ITestAction
{
	public ActionTargets Targets => ActionTargets.Test;

	public void BeforeTest(ITest test) { }

	public void AfterTest(ITest test)
	{
		if (TestContext.CurrentContext.Result.Outcome.Status is TestStatus.Failed)
		{
			SaveAsync(test.MethodName!).GetAwaiter().GetResult();
		}
	}

	private static async Task SaveAsync(string testName)
	{
		// Other tests open and close pages meanwhile, so loop over a copy
		foreach (var page in SetUpFixture.Browser.Contexts.ToArray().SelectMany(context => context.Pages.ToArray()).ToArray())
		{
			var path = Path.GetFullPath($"{Constants.ScreenshotFolder}/failed/{testName}-{Guid.NewGuid().ToString("N")[..6]}.png");
			try
			{
				await page.ScreenshotAsync(new PageScreenshotOptions { Path = path });
				TestContext.Out.WriteLine($"{page.Url} is shown in {path}");
			}
			catch (PlaywrightException exception)
			{
				TestContext.Out.WriteLine($"Could not take a screenshot of {page.Url}: {exception.Message}");
			}
		}
	}
}
