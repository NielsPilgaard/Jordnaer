using Jordnaer.E2E.Tests.Infrastructure;
using Microsoft.Playwright;

namespace Jordnaer.E2E.Tests.PageObjects;

/// <summary>
/// Page Object Model for a person's public profile (/{userName}).
/// </summary>
public class PublicProfilePage(IPage page)
{
	public ILocator EditLink => page.GetByRole(AriaRole.Link, new PageGetByRoleOptions { Name = "Redigér profil" });
	public ILocator WriteButton => page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Skriv til" });

	public async Task NavigateToAsync(string baseUrl, string userName)
	{
		await page.GotoAsync($"{baseUrl}/{userName}");
		await page.WaitForBlazorAsync();
	}

	public ILocator GroupLink(string groupName) =>
		page.GetByRole(AriaRole.Link, new PageGetByRoleOptions { Name = groupName });

	public ILocator Heading(string name) =>
		page.GetByRole(AriaRole.Heading, new PageGetByRoleOptions { Name = name });
}
