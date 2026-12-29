using System.Text.RegularExpressions;
using Jordnaer.E2E.Tests.Infrastructure;
using Microsoft.Playwright;

namespace Jordnaer.E2E.Tests.PageObjects;

/// <summary>
/// Page Object Model for signing up: /Account/Register and the two steps of completing a profile.
/// </summary>
public class SignUpPage(IPage page)
{
	public ILocator CheckEmailMessage => page.GetByText("Check venligst din email");

	public async Task RegisterAsync(string email, string password)
	{
		await page.GetByRole(AriaRole.Heading, new PageGetByRoleOptions { Name = "Opret en ny konto" }).WaitForAsync();
		await page.Locator("#email").FillAsync(email);
		await page.Locator("#password").FillAsync(password);
		await page.Locator("#confirm-password").FillAsync(password);
		await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Opret", Exact = true }).ClickAsync();
	}

	public async Task CompleteProfileAsync(string firstName, string lastName, string zipCode, string zipCodeAndCity)
	{
		await page.WaitForBlazorAsync();
		// A click waits until the loading overlay is gone. Text typed before that is lost.
		// It's only a trial, because the server answers a real click by moving the focus back to the field while the next is filled.
		await page.GetByLabel("Fornavn").ClickAsync(new LocatorClickOptions { Trial = true });
		await page.GetByLabel("Fornavn").FillAsync(firstName);
		await page.GetByLabel("Efternavn").FillAsync(lastName);
		await page.GetByLabel("Område").FillAsync(zipCode);
		await page.GetByText(zipCodeAndCity, new PageGetByTextOptions { Exact = true }).ChooseAsync();
		await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Næste" }).ClickAsync();

		await Assertions.Expect(page).ToHaveURLAsync(new Regex("/CompleteProfileInterests"));
		await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Fuldfør profil" }).ClickAsync();
	}
}
