using Jordnaer.Database;
using Jordnaer.E2E.Tests.Infrastructure;
using Jordnaer.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright.NUnit;
using NUnit.Framework;

namespace Jordnaer.E2E.Tests.AuthenticatedTests;

[Parallelizable(ParallelScope.None)]
[TestFixture]
[Category(nameof(TestCategory.UI))]
[Category(nameof(TestCategory.Authenticated))]
public class GroupDetailsTests : BrowserTest
{
	private static IDbContextFactory<JordnaerDbContext> ContextFactory =>
		SetUpFixture.Services.GetRequiredService<IDbContextFactory<JordnaerDbContext>>();

	[Test]
	public async Task Invited_User_Can_Accept_Write_And_Leave()
	{
		var groupName = await AddGroupWithInviteForUserAAsync();
		var page = await SetUpFixture.Context.NewPageAsync();
		var groupPage = page.CreateGroupDetailsPage();
		await groupPage.NavigateToAsync(SetUpFixture.BaseUrl, groupName);

		await groupPage.AcceptButton.ClickAsync();
		await groupPage.WritePostButton.ClickAsync();
		await Expect(groupPage.PostField).ToBeFocusedAsync();

		await groupPage.CancelLeaveAsync();
		await Expect(groupPage.WritePostButton).ToBeVisibleAsync();

		await groupPage.LeaveAsync();
		await Expect(groupPage.JoinButton).ToBeVisibleAsync();
		await Expect(groupPage.MembersOnlyNotice).ToBeVisibleAsync();

		await page.CloseAsync();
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
