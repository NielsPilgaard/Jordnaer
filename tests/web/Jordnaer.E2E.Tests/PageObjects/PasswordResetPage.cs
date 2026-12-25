using Microsoft.Playwright;

namespace Jordnaer.E2E.Tests.PageObjects;

/// <summary>
/// Page Object Model for /Account/ForgotPassword and /Account/ResetPassword.
/// </summary>
public class PasswordResetPage(IPage page)
{
	public ILocator CheckEmailMessage => page.GetByText("Tjek venligst din email");
	public ILocator PasswordChangedMessage => page.GetByText("Din adgangskode er blevet nulstillet");

	private ILocator EmailInput => page.GetByPlaceholder("navn@eksempel.com");

	public async Task RequestAsync(string email)
	{
		// The login page has the same email field
		await page.GetByRole(AriaRole.Heading, new PageGetByRoleOptions { Name = "Glemt din adgangskode?" }).WaitForAsync();
		await EmailInput.FillAsync(email);
		await Button("Nulstil adgangskode").ClickAsync();
	}

	public async Task ResetAsync(string email, string password)
	{
		await EmailInput.FillAsync(email);
		await page.Locator("input[name='Input.Password']").FillAsync(password);
		await page.Locator("input[name='Input.ConfirmPassword']").FillAsync(password);
		await Button("Nulstil").ClickAsync();
	}

	private ILocator Button(string name) =>
		page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = name, Exact = true });
}
