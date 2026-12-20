using Jordnaer.Database;
using Jordnaer.E2E.Tests.Infrastructure;
using Jordnaer.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using Microsoft.Playwright.NUnit;
using NUnit.Framework;

namespace Jordnaer.E2E.Tests.AuthenticatedTests;

[Parallelizable(ParallelScope.None)]
[TestFixture]
[Category(nameof(TestCategory.UI))]
[Category(nameof(TestCategory.Authenticated))]
public class PublicProfileTests : PlaywrightTest
{
	private const string ChildName = "Alma";

	[Test]
	public async Task Logged_In_User_Sees_Other_Profile_With_Age_But_No_Birth_Date()
	{
		var birthDate = DateTime.UtcNow.AddYears(-4).AddDays(-40);
		var userName = await AddChildToUserBAsync(birthDate);
		var page = await SetUpFixture.Context.NewPageAsync();

		await page.GotoAsync($"{SetUpFixture.BaseUrl}/{userName}");
		await page.WaitForLoadStateAsync(LoadState.NetworkIdle);

		await Expect(page.GetByRole(AriaRole.Heading, new PageGetByRoleOptions { Name = ChildName })).ToBeVisibleAsync();
		await Expect(page.GetByText("4 år", new PageGetByTextOptions { Exact = true })).ToBeVisibleAsync();
		Assert.That(await page.ContentAsync(), Does.Not.Contain(birthDate.ToString("d")));
		await page.CloseAsync();
	}

	[Test]
	public async Task Other_Profile_Shows_Shared_Groups_But_Not_Their_Other_Groups()
	{
		var (userName, sharedGroup, otherGroup) = await AddGroupsForUserBAsync();
		var page = await SetUpFixture.Context.NewPageAsync();
		var profilePage = page.CreatePublicProfilePage();
		await profilePage.NavigateToAsync(SetUpFixture.BaseUrl, userName);

		await Expect(profilePage.WriteButton).ToBeEnabledAsync();
		await Expect(profilePage.EditLink).ToHaveCountAsync(0);
		await Expect(profilePage.GroupLink(otherGroup)).ToHaveCountAsync(0);

		await profilePage.GroupLink(sharedGroup).ClickAsync();
		await Expect(profilePage.Heading(sharedGroup)).ToBeVisibleAsync();
		await page.CloseAsync();
	}

	[Test]
	public async Task Own_Profile_Has_Edit_Button_Instead_Of_Write_Button()
	{
		var page = await SetUpFixture.Context.NewPageAsync();
		var profilePage = page.CreatePublicProfilePage();
		await profilePage.NavigateToAsync(SetUpFixture.BaseUrl, E2eWebApplicationFactory.UserAEmail);

		await Expect(profilePage.EditLink).ToBeVisibleAsync();
		await Expect(profilePage.WriteButton).ToHaveCountAsync(0);
		await page.CloseAsync();
	}

	[Test]
	public async Task Logged_In_User_Can_Open_User_Search()
	{
		var page = await SetUpFixture.Context.NewPageAsync();

		await page.GotoAsync($"{SetUpFixture.BaseUrl}/users");
		await page.WaitForLoadStateAsync(LoadState.NetworkIdle);

		await Expect(page.GetByText("Find familier")).ToBeVisibleAsync();
		await page.CloseAsync();
	}

	private static async Task<(string UserName, string SharedGroup, string OtherGroup)> AddGroupsForUserBAsync()
	{
		var contextFactory = SetUpFixture.Services.GetRequiredService<IDbContextFactory<JordnaerDbContext>>();
		await using var context = await contextFactory.CreateDbContextAsync();

		var userA = await context.UserProfiles.SingleAsync(user => user.UserName == E2eWebApplicationFactory.UserAEmail);
		var userB = await context.UserProfiles.SingleAsync(user => user.UserName == E2eWebApplicationFactory.UserBEmail);

		var shared = AddGroup(context, "Faelles", userA.Id, userB.Id);
		var other = AddGroup(context, "Anden", userB.Id);
		await context.SaveChangesAsync();

		return (userB.UserName!, shared, other);
	}

	private static string AddGroup(JordnaerDbContext context, string name, params string[] memberIds)
	{
		var groupId = Guid.NewGuid();
		var group = new Group
		{
			Id = groupId,
			Name = $"{name}-{groupId:N}",
			ShortDescription = "Vi leger sammen",
			CreatedUtc = DateTime.UtcNow,
			Memberships = [.. memberIds.Select(id => new GroupMembership
			{
				GroupId = groupId,
				UserProfileId = id,
				MembershipStatus = MembershipStatus.Active
			})]
		};
		context.Groups.Add(group);

		return group.Name;
	}

	private static async Task<string> AddChildToUserBAsync(DateTime birthDate)
	{
		var contextFactory = SetUpFixture.Services.GetRequiredService<IDbContextFactory<JordnaerDbContext>>();
		await using var context = await contextFactory.CreateDbContextAsync();

		var userB = await context.UserProfiles.SingleAsync(user => user.UserName == E2eWebApplicationFactory.UserBEmail);
		context.ChildProfiles.Add(new ChildProfile
		{
			FirstName = ChildName,
			DateOfBirth = birthDate,
			UserProfileId = userB.Id
		});
		await context.SaveChangesAsync();

		return userB.UserName!;
	}
}
