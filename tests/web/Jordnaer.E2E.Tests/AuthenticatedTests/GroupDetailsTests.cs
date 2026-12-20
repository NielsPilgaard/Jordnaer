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
public class GroupDetailsTests : PlaywrightTest
{
	private static IDbContextFactory<JordnaerDbContext> ContextFactory =>
		SetUpFixture.Services.GetRequiredService<IDbContextFactory<JordnaerDbContext>>();

	[Test]
	public async Task Invited_User_Can_Accept_Write_And_Leave()
	{
		var groupName = await AddGroupWithInviteForUserAAsync();
		var page = await SetUpFixture.Context.NewPageAsync();
		await page.GotoAsync($"{SetUpFixture.BaseUrl}/groups/{groupName}");
		await page.WaitForLoadStateAsync(LoadState.NetworkIdle);

		await Button(page, "Acceptér").ClickAsync();
		await Button(page, "Skriv opslag").ClickAsync();
		await Expect(page.GetByPlaceholder("Del noget med gruppen...")).ToBeFocusedAsync();

		await LeaveAsync(page, "Annuller");
		await Expect(Button(page, "Skriv opslag")).ToBeVisibleAsync();

		await LeaveAsync(page, "Forlad gruppen");
		await Expect(Button(page, "Bliv medlem")).ToBeVisibleAsync();
		await Expect(page.GetByText("Opslag er kun for medlemmer")).ToBeVisibleAsync();

		await page.CloseAsync();
	}

	private static ILocator Button(IPage page, string name) =>
		page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = name, Exact = true });

	private static async Task LeaveAsync(IPage page, string answer)
	{
		await Button(page, "Flere valg").ClickAsync();
		await page.Locator(".mud-menu-item", new PageLocatorOptions { HasText = "Forlad gruppen" }).ClickAsync();

		var dialog = page.GetByRole(AriaRole.Dialog);
		await dialog.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = answer, Exact = true }).ClickAsync();
		await dialog.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Hidden });
	}

	private static async Task<string> AddGroupWithInviteForUserAAsync()
	{
		await using var context = await ContextFactory.CreateDbContextAsync();
		var userA = await context.UserProfiles.SingleAsync(user => user.UserName == E2eWebApplicationFactory.UserAEmail);
		var userB = await context.UserProfiles.SingleAsync(user => user.UserName == E2eWebApplicationFactory.UserBEmail);

		var groupId = Guid.NewGuid();
		var group = new Group
		{
			Id = groupId,
			Name = $"Detaljer-{groupId:N}",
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
				},
				new GroupMembership
				{
					GroupId = groupId,
					UserProfileId = userA.Id,
					MembershipStatus = MembershipStatus.PendingApprovalFromUser,
					PermissionLevel = PermissionLevel.Write
				}
			]
		};
		context.Groups.Add(group);
		await context.SaveChangesAsync();

		return group.Name;
	}
}
