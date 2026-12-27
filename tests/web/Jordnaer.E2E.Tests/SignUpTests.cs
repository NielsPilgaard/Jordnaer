using System.Text.RegularExpressions;
using Jordnaer.E2E.Tests.Infrastructure;
using Microsoft.Playwright;
using Microsoft.Playwright.NUnit;
using NUnit.Framework;

namespace Jordnaer.E2E.Tests;

/// <summary>
/// The way from first visit to group member, which most of the site exists for.
/// </summary>
[Parallelizable(ParallelScope.All)]
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
[TestFixture]
[Category(nameof(TestCategory.UI))]
public class SignUpTests : PlaywrightTest
{
	private const string Password = "E2eNyBruger1";
	private const string GroupName = E2eWebApplicationFactory.SeededGroupName;

	private static string NewEmail() => $"{Guid.NewGuid():N}@e2e.test";

	private static Task<IPage> NewPhonePageAsync() => SetUpFixture.Browser.NewPageAsync(new BrowserNewPageOptions
	{
		ViewportSize = new ViewportSize { Width = 390, Height = 844 }
	});

	[Test]
	public async Task Visitor_Finds_A_Group_By_Zip_Code_Signs_Up_And_Becomes_A_Member()
	{
		var email = NewEmail();
		var lastName = $"Holm{Guid.NewGuid().ToString("N")[..8]}";
		var page = await NewPhonePageAsync();
		var landingPage = page.CreateLandingPage();
		var groupPage = page.CreateGroupDetailsPage();
		var signUpPage = page.CreateSignUpPage();

		// Finds the group
		await landingPage.NavigateAsync(SetUpFixture.BaseUrl);
		await landingPage.CookieNotice.GetByRole(AriaRole.Button).ClickAsync();
		await landingPage.ZipCode.FillAsync("8240");
		await landingPage.FindGroupsButton.ClickAsync();
		await Expect(page).ToHaveURLAsync(new Regex(@"/groups\?postnummer=8240"));
		await page.WaitForBlazorAsync();
		await page.Locator("a.group-card").Filter(new LocatorFilterOptions { HasText = GroupName }).ClickAsync();
		await page.WaitForBlazorAsync();
		await Expect(groupPage.MembersOnlyNotice).ToBeVisibleAsync();
		await Expect(page.GetByText("Hemmelig Vej")).ToHaveCountAsync(0);

		// Signs up
		await groupPage.SignUpLink.ClickAsync();
		await signUpPage.RegisterAsync(email, Password);
		await Expect(signUpPage.CheckEmailMessage).ToBeVisibleAsync();
		await page.GotoAsync(await SetUpFixture.Emails.GetLinkAsync(email, "Bekræft din konto", "/Account/ConfirmEmail"));
		await signUpPage.CompleteProfileAsync("Ada", lastName, "8240", "8240 Risskov");

		// Is sent back to the group
		await Expect(page).ToHaveURLAsync(new Regex($"/groups/{Regex.Escape(Uri.EscapeDataString(GroupName))}$"));
		await groupPage.JoinButton.ClickAsync();
		await Expect(groupPage.RequestSentButton).ToBeVisibleAsync();

		// The owner approves
		var ownerPage = await SetUpFixture.ContextB.NewPageAsync();
		var membersPage = ownerPage.CreateGroupMembersPage();
		await membersPage.NavigateToAsync(SetUpFixture.BaseUrl, GroupName);
		await membersPage.ApproveAsync(lastName);
		await Expect(membersPage.GetMember(lastName)).Not.ToContainTextAsync("Afventer");
		await ownerPage.CloseAsync();

		await groupPage.NavigateToAsync(SetUpFixture.BaseUrl, GroupName);
		await Expect(groupPage.WritePostButton).ToBeVisibleAsync();

		await page.CloseAsync();
	}

	[Test]
	public async Task User_Can_Not_Log_In_Before_Confirming_The_Email()
	{
		var email = NewEmail();
		var page = await NewPhonePageAsync();
		await page.GotoAsync($"{SetUpFixture.BaseUrl}/Account/Register");
		await page.CreateSignUpPage().RegisterAsync(email, Password);
		await Expect(page.CreateSignUpPage().CheckEmailMessage).ToBeVisibleAsync();

		var loginPage = page.CreateLoginPage();
		await loginPage.NavigateAsync(SetUpFixture.BaseUrl);
		await loginPage.SubmitAsync(email, Password);

		await Expect(loginPage.InvalidLoginMessage).ToBeVisibleAsync();

		await page.CloseAsync();
	}

	[Test]
	public async Task Forgotten_Password_Can_Be_Replaced()
	{
		const string newPassword = "E2eNyKode2";
		var email = NewEmail();
		var page = await NewPhonePageAsync();
		var signUpPage = page.CreateSignUpPage();
		await page.GotoAsync($"{SetUpFixture.BaseUrl}/Account/Register");
		await signUpPage.RegisterAsync(email, Password);
		await page.GotoAsync(await SetUpFixture.Emails.GetLinkAsync(email, "Bekræft din konto", "/Account/ConfirmEmail"));
		await Expect(page).ToHaveURLAsync($"{SetUpFixture.BaseUrl}/CompleteProfile");
		await page.Context.ClearCookiesAsync();

		var loginPage = page.CreateLoginPage();
		await loginPage.NavigateAsync(SetUpFixture.BaseUrl);
		await loginPage.GetForgotPasswordLink().ClickAsync();
		var resetPage = page.CreatePasswordResetPage();
		await resetPage.RequestAsync(email);
		await Expect(resetPage.CheckEmailMessage).ToBeVisibleAsync();
		await page.GotoAsync(await SetUpFixture.Emails.GetLinkAsync(email, "Nulstil din adgangskode", "/Account/ResetPassword"));
		await resetPage.ResetAsync(email, newPassword);
		await Expect(resetPage.PasswordChangedMessage).ToBeVisibleAsync();

		await loginPage.NavigateAsync(SetUpFixture.BaseUrl);
		await loginPage.SubmitAsync(email, Password);
		await Expect(loginPage.InvalidLoginMessage).ToBeVisibleAsync();
		await loginPage.LoginAsync(email, newPassword);
		await Expect(page.GetByText("Velkommen tilbage")).ToBeVisibleAsync();

		await page.CloseAsync();
	}
}
