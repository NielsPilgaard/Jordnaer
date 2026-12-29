using FluentAssertions;
using Jordnaer.Database;
using Jordnaer.Shared;
using Jordnaer.Tests.Infrastructure;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Jordnaer.Tests.Groups;

[Trait("Category", "IntegrationTest")]
[Collection(nameof(SqlServerContainerCollection))]
public class RejectedByGroupMigrationTests(SqlServerContainer<JordnaerDbContext> sqlServerContainer)
{
	private const string MigrationBefore = "20261227080247_RenameHjemmeskoleAndAddHjemmepasning";

	[Fact]
	public async Task Migrating_Remembers_Who_Was_Rejected_Before_Invite_Links_Existed()
	{
		await using var context = CreateContextForNewDatabase();
		await context.Database.MigrateAsync(MigrationBefore);

		var group = new Group { Id = Guid.NewGuid(), Name = "Legegruppe", ShortDescription = "Vi leger sammen" };
		context.Groups.Add(group);
		string[] userIds = ["member", "rejected", "left", "new-request", "asked-again"];
		context.UserProfiles.AddRange(userIds.Select(id => new UserProfile { Id = id, UserName = id }));
		await context.SaveChangesAsync();

		await AddMembershipAsync("member", MembershipStatus.Active, daysUntilChange: 1);
		await AddMembershipAsync("rejected", MembershipStatus.Rejected, daysUntilChange: 1);
		await AddMembershipAsync("left", MembershipStatus.Left, daysUntilChange: 1);
		await AddMembershipAsync("new-request", MembershipStatus.PendingApprovalFromGroup, daysUntilChange: 0);
		await AddMembershipAsync("asked-again", MembershipStatus.PendingApprovalFromGroup, daysUntilChange: 1);

		await context.Database.MigrateAsync();

		var rejected = await context.GroupMemberships.Where(x => x.RejectedByGroup).Select(x => x.UserProfileId).ToListAsync();
		rejected.Should().BeEquivalentTo("rejected", "asked-again");

		// The model already has the new column, so EF can't add rows to the old table
		async Task AddMembershipAsync(string userId, MembershipStatus status, int daysUntilChange)
		{
			var created = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
			await context.Database.ExecuteSqlAsync($"""
				INSERT INTO [GroupMemberships] ([GroupId], [UserProfileId], [UserInitiatedMembership], [CreatedUtc], [LastUpdatedUtc],
					[MembershipStatus], [PermissionLevel], [OwnershipLevel], [EmailOnNewPost])
				VALUES ({group.Id}, {userId}, 1, {created}, {created.AddDays(daysUntilChange)}, {(int)status}, 1, 1, 1)
				""");
		}
	}

	private JordnaerDbContext CreateContextForNewDatabase()
	{
		var connectionString = new SqlConnectionStringBuilder(sqlServerContainer.Container.GetConnectionString())
		{
			InitialCatalog = $"RejectedByGroupMigration-{Guid.NewGuid()}"
		}.ConnectionString;

		return new JordnaerDbContext(new DbContextOptionsBuilder<JordnaerDbContext>()
									 .UseSqlServer(connectionString, options => options.UseNetTopologySuite())
									 .Options);
	}
}
