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
		var groupName = await AddGroupAsync(MembershipStatus.PendingApprovalFromUser);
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

	[Test]
	public async Task Admin_Can_Find_And_Invite_A_User()
	{
		var groupName = await AddGroupAsync(statusOfUserA: null);
		var page = await SetUpFixture.ContextB.NewPageAsync();
		var groupPage = page.CreateGroupDetailsPage();
		await groupPage.NavigateToAsync(SetUpFixture.BaseUrl, groupName);

		await groupPage.InviteAsync("User A");

		Assert.That((await GetMembershipOfUserAAsync(groupName))?.MembershipStatus, Is.EqualTo(MembershipStatus.PendingApprovalFromUser));
		await page.CloseAsync();
	}

	[Test]
	public async Task Admin_Can_Change_The_Rights_Of_A_Member_And_Remove_Them()
	{
		var groupName = await AddGroupAsync(MembershipStatus.Active);
		var page = await SetUpFixture.ContextB.NewPageAsync();
		var membersPage = page.CreateGroupMembersPage();
		await membersPage.NavigateToAsync(SetUpFixture.BaseUrl, groupName);

		await membersPage.MakeAdministratorAsync("User A");
		Assert.That((await GetMembershipOfUserAAsync(groupName))?.PermissionLevel, Is.EqualTo(PermissionLevel.Admin));

		await membersPage.RemoveAsync("User A");
		// Disabled until the removal is saved
		await Expect(membersPage.AddButton("User A")).ToBeEnabledAsync();
		Assert.That((await GetMembershipOfUserAAsync(groupName))?.MembershipStatus, Is.EqualTo(MembershipStatus.Rejected));

		// Comes back without the administrator rights
		await membersPage.AddButton("User A").ClickAsync();
		await Expect(membersPage.GetOrdinaryMember("User A")).ToBeVisibleAsync();
		// The list changes before the save, and the message about it looks like the earlier ones
		await Assert.ThatAsync(async () => (await GetMembershipOfUserAAsync(groupName))?.MembershipStatus,
			Is.EqualTo(MembershipStatus.Active).After(5_000, 100));
		Assert.That((await GetMembershipOfUserAAsync(groupName))?.PermissionLevel, Is.EqualTo(PermissionLevel.Write));

		await page.CloseAsync();
	}

	[Test]
	public async Task Only_Administrators_Can_Open_The_Edit_Page()
	{
		var groupName = await AddGroupAsync(MembershipStatus.Active);
		await using var context = await ContextFactory.CreateDbContextAsync();
		var groupId = await context.Groups.Where(group => group.Name == groupName).Select(group => group.Id).SingleAsync();

		var memberPage = await SetUpFixture.Context.NewPageAsync();
		await memberPage.GotoAsync($"{SetUpFixture.BaseUrl}/groups/{groupId}/edit");
		await Expect(memberPage.GetByText("du har ikke adgang til at redigere den")).ToBeVisibleAsync();
		await Expect(memberPage.GetByLabel("Gruppenavn")).ToHaveCountAsync(0);
		await memberPage.CloseAsync();

		var adminPage = await SetUpFixture.ContextB.NewPageAsync();
		await adminPage.GotoAsync($"{SetUpFixture.BaseUrl}/groups/{groupId}/edit");
		await Expect(adminPage.GetByLabel("Gruppenavn")).ToHaveValueAsync(groupName);
		await adminPage.CloseAsync();
	}

	[Test]
	public async Task Outsider_Can_Write_To_The_Group_And_Gets_An_Answer()
	{
		var groupName = await AddGroupAsync(statusOfUserA: null);
		var question = $"Er der plads? {Guid.NewGuid():N}";
		var answer = $"Ja, kom endelig {Guid.NewGuid():N}";
		var adminPage = await SetUpFixture.ContextB.NewPageAsync();
		var adminChat = adminPage.CreateChatPage();
		await adminChat.NavigateAsync(SetUpFixture.BaseUrl);
		var page = await SetUpFixture.Context.NewPageAsync();
		var groupPage = page.CreateGroupDetailsPage();
		await groupPage.NavigateToAsync(SetUpFixture.BaseUrl, groupName);

		await groupPage.WriteToGroupAsync(question);
		await Expect(groupPage.MessageSentConfirmation).ToBeVisibleAsync();

		// The administrator sees who wrote, and to which group
		var thread = adminChat.GetThread(question);
		await Expect(thread).ToContainTextAsync("User A");
		await Expect(thread).ToContainTextAsync(groupName);
		await thread.ClickAsync();
		await Expect(adminChat.GetHeaderLink("User A")).ToBeVisibleAsync();
		await adminChat.SendMessageAsync(answer);
		await Expect(adminChat.MessageSentMark).ToBeVisibleAsync();

		// The person sees the group, and the button now opens the same conversation
		await groupPage.WriteToGroupButton.ClickAsync();
		var chat = page.CreateChatPage();
		await Expect(chat.GetMessage(answer)).ToBeVisibleAsync();
		await Expect(chat.GetMessage(question)).ToBeVisibleAsync();
		await Expect(chat.GetHeaderLink(groupName)).ToHaveAttributeAsync("href", $"/groups/{Uri.EscapeDataString(groupName)}");

		await page.CloseAsync();
		await adminPage.CloseAsync();
	}

	private static async Task<GroupMembership?> GetMembershipOfUserAAsync(string groupName)
	{
		await using var context = await ContextFactory.CreateDbContextAsync();
		return await context.GroupMemberships.AsNoTracking().SingleOrDefaultAsync(membership =>
			membership.Group.Name == groupName && membership.UserProfile.UserName == E2eWebApplicationFactory.UserAEmail);
	}

	/// <summary>
	/// Adds a group owned by user B.
	/// </summary>
	private static async Task<string> AddGroupAsync(MembershipStatus? statusOfUserA)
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
				}
			]
		};
		if (statusOfUserA is not null)
		{
			group.Memberships.Add(new GroupMembership
			{
				GroupId = groupId,
				UserProfileId = userA.Id,
				MembershipStatus = statusOfUserA.Value,
				PermissionLevel = PermissionLevel.Write
			});
		}

		context.Groups.Add(group);
		await context.SaveChangesAsync();

		return group.Name;
	}
}
