using Microsoft.Playwright;

namespace Jordnaer.E2E.Tests.PageObjects;

/// <summary>
/// Page Object Model for the static landing page, which logged-out visitors see on /
/// Encapsulates selectors and actions to reduce coupling between tests and UI structure
/// </summary>
public class LandingPage(IPage page)
{
	public ILocator Hero => page.Locator(".hero");
	public ILocator CenterImage => page.Locator("img#landing-page-center-image");
	public ILocator ZipCode => page.GetByLabel("Dit postnummer");
	public ILocator FindGroupsButton => page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Find grupper" });
	public ILocator Groups => page.Locator("#groups");
	public ILocator GroupCards => Groups.Locator("li a");
	public ILocator CookieNotice => page.Locator("#cookie-notice");

	public ILocator GetMenuLink(string linkText) => GetLink(AriaRole.Banner, linkText);
	public ILocator GetMainLink(string linkText) => GetLink(AriaRole.Main, linkText);
	public ILocator GetFooterLink(string linkText) => GetLink(AriaRole.Contentinfo, linkText);

	public async Task NavigateAsync(string baseUrl) =>
		await page.GotoAsync($"{baseUrl}/", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });

	private ILocator GetLink(AriaRole section, string linkText) =>
		page.GetByRole(section).GetByRole(AriaRole.Link, new LocatorGetByRoleOptions { Name = linkText, Exact = true });
}
