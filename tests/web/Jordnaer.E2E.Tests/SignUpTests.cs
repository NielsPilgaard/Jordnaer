using System.Text.RegularExpressions;
using Jordnaer.Database;
using Jordnaer.E2E.Tests.Infrastructure;
using Jordnaer.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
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
		await page.CreateGroupSearchPage().GetGroupCard(GroupName).ClickAsync();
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
	public async Task Visitor_With_An_Invite_Link_Signs_Up_And_Becomes_A_Member_Without_Approval()
	{
		var groupName = await AddGroupOwnedByUserBAsync();
		var ownerPage = await SetUpFixture.ContextB.NewPageAsync();
		var ownerGroupPage = ownerPage.CreateGroupDetailsPage();
		await ownerGroupPage.NavigateToAsync(SetUpFixture.BaseUrl, groupName);
		var invitePath = await ownerGroupPage.CreateInviteLinkAsync();
		await Expect(ownerGroupPage.InviteQrCode).ToBeVisibleAsync();
		Assert.That((await ownerGroupPage.DownloadQrCodeAsync()).SuggestedFilename, Does.EndWith(".png"));

		// Signs up from the link
		var email = NewEmail();
		var page = await NewPhonePageAsync();
		var groupPage = page.CreateGroupDetailsPage();
		var signUpPage = page.CreateSignUpPage();
		await page.GotoAsync($"{SetUpFixture.BaseUrl}{invitePath}");
		await groupPage.SignUpLink.ClickAsync();
		await signUpPage.RegisterAsync(email, Password);
		await page.GotoAsync(await SetUpFixture.Emails.GetLinkAsync(email, "Bekræft din konto", "/Account/ConfirmEmail"));
		await signUpPage.CompleteProfileAsync("Ida", $"Lund{Guid.NewGuid().ToString("N")[..8]}", "8240", "8240 Risskov");

		// Is sent back to the invitation, and needs one click
		await Expect(page).ToHaveURLAsync($"{SetUpFixture.BaseUrl}{invitePath}");
		await groupPage.JoinButton.ClickAsync();
		await Expect(groupPage.WritePostButton).ToBeVisibleAsync();
		var groupUrl = new Regex($"/groups/{Regex.Escape(Uri.EscapeDataString(groupName))}$");
		await Expect(page).ToHaveURLAsync(groupUrl);

		// A member goes straight to the group
		await page.GotoAsync($"{SetUpFixture.BaseUrl}{invitePath}");
		await Expect(page).ToHaveURLAsync(groupUrl);
		await page.CloseAsync();

		// The link stops working when the owner closes it
		await ownerGroupPage.RevokeInviteLinkAsync();
		await Expect(ownerPage.GetByText("Invitationen er lukket.")).ToBeVisibleAsync();
		await ownerPage.CloseAsync();
		var lateVisitorPage = await NewPhonePageAsync();
		await lateVisitorPage.GotoAsync($"{SetUpFixture.BaseUrl}{invitePath}");
		await Expect(lateVisitorPage.GetByText("Invitationen virker ikke længere")).ToBeVisibleAsync();
		await lateVisitorPage.GetByRole(AriaRole.Link, new PageGetByRoleOptions { Name = "Se gruppen" }).ClickAsync();
		await Expect(lateVisitorPage).ToHaveURLAsync(groupUrl);
		await lateVisitorPage.CloseAsync();
	}

	private static async Task<string> AddGroupOwnedByUserBAsync()
	{
		var contextFactory = SetUpFixture.Services.GetRequiredService<IDbContextFactory<JordnaerDbContext>>();
		await using var context = await contextFactory.CreateDbContextAsync();
		var userB = await context.UserProfiles.SingleAsync(user => user.UserName == E2eWebApplicationFactory.UserBEmail);

		var groupId = Guid.NewGuid();
		var group = new Shared.Group
		{
			Id = groupId,
			Name = $"Invitation-{groupId:N}",
			ShortDescription = "Vi leger sammen",
			CreatedUtc = DateTime.UtcNow,
			Memberships =
			[
				new GroupMembership
				{
					GroupId = groupId,
					UserProfileId = userB.Id,
					MembershipStatus = MembershipStatus.Active,
					OwnershipLevel = OwnershipLevel.Owner,
					PermissionLevel = PermissionLevel.Admin
				}
			]
		};
		context.Groups.Add(group);
		await context.SaveChangesAsync();

		return group.Name;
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
