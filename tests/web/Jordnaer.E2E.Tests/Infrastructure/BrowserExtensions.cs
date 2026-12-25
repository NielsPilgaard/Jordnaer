using Microsoft.Playwright;

namespace Jordnaer.E2E.Tests.Infrastructure;

public static class BrowserExtensions
{
	/// <summary>
	/// The server sends a page that looks ready, but clicks and text are lost until Blazor has drawn it again.
	/// Only elements drawn by a running Blazor have these attributes.
	/// </summary>
	public static async Task WaitForBlazorAsync(this IPage page)
	{
		await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
		await page.WaitForFunctionAsync("""
			() => [...document.querySelectorAll('*')].some(element =>
				element.getAttributeNames().some(name => name.startsWith('_bl_')))
			""");
	}

	/// <summary>
	/// Chooses a suggestion and waits until the list has closed. Blazor ignores a click on a suggestion that it's
	/// drawing again at the same moment, so it may take another click.
	/// </summary>
	public static async Task ChooseAsync(this ILocator suggestion)
	{
		const int attempts = 3;

		for (var attempt = 1; ; attempt++)
		{
			await suggestion.ClickAsync();
			try
			{
				await suggestion.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Hidden, Timeout = 3_000 });
				return;
			}
			catch (TimeoutException) when (attempt < attempts)
			{
				// Not chosen yet
			}
		}
	}

	public static async Task Login(
		this IBrowser browser,
		IPlaywright playwright,
		string baseUrl,
		string email,
		string password,
		string storageStatePath)
	{
		var page = await browser.NewPageAsync(playwright, loadAuthenticationState: false);

		try
		{
			var loginPage = page.CreateLoginPage();
			await loginPage.NavigateAsync(baseUrl);
			await loginPage.LoginAsync(email, password);

			await page.Context.StorageStateAsync(new BrowserContextStorageStateOptions
			{
				Path = storageStatePath
			});
		}
		finally
		{
			await page.CloseAsync();
		}
	}

	public static async Task<IPage> NewPageAsync(
		this IBrowser browser,
		IPlaywright playwright,
		bool loadAuthenticationState = true,
		string storageStatePath = "auth.json")
	{
		var newPageOptions = new BrowserNewPageOptions();

		if (loadAuthenticationState)
		{
			newPageOptions.StorageStatePath = storageStatePath;
		}

		if (TestConfiguration.Values.Device is null)
		{
			return await browser.NewPageAsync(newPageOptions);
		}

		var device = playwright.Devices[TestConfiguration.Values.Device];

		newPageOptions.ViewportSize = device.ViewportSize;
		newPageOptions.UserAgent = device.UserAgent;

		return await browser.NewPageAsync(newPageOptions);
	}
}
