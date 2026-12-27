using FluentAssertions;
using Jordnaer.Database;
using Jordnaer.Shared;
using Jordnaer.Tests.Infrastructure;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Jordnaer.Tests.Category;

[Trait("Category", "IntegrationTest")]
[Collection(nameof(SqlServerContainerCollection))]
public class CategoryMigrationTests(SqlServerContainer<JordnaerDbContext> sqlServerContainer)
{
	private const string MigrationBefore = "20260213213401_AddNotifications";

	[Fact]
	public async Task Migrating_An_Empty_Database_Leaves_Room_For_All_Seeded_Categories()
	{
		// Arrange
		await using var context = CreateContextForNewDatabase();

		// Act
		await context.Database.MigrateAsync();
		await context.InsertCategoriesAsync();
		await context.SaveChangesAsync();

		// Assert
		var names = await context.Categories.AsNoTracking().Select(category => category.Name).ToListAsync();
		names.Should().BeEquivalentTo("Hjemmeundervisning", "Hjemmepasning", "Legeaftale", "Privat Dagpleje",
			"Forældregruppe", "Sportsaktiviteter", "Andet");
	}

	[Fact]
	public async Task Migrating_A_Filled_Database_Renames_Hjemmeskole_For_Those_Who_Chose_It()
	{
		// Arrange
		await using var context = CreateContextForNewDatabase();
		await context.Database.MigrateAsync(MigrationBefore);

		var hjemmeskole = new Shared.Category { Name = "Hjemmeskole" };
		context.Categories.Add(new Shared.Category { Name = "Legeaftale" });
		context.UserProfiles.Add(new UserProfile { Id = "parent", Categories = [hjemmeskole] });
		await context.SaveChangesAsync();
		context.ChangeTracker.Clear();

		// Act
		await context.Database.MigrateAsync();

		// Assert
		var names = await context.Categories.AsNoTracking().Select(category => category.Name).ToListAsync();
		names.Should().BeEquivalentTo("Hjemmeundervisning", "Hjemmepasning", "Legeaftale");

		var profile = await context.UserProfiles.AsNoTracking().Include(user => user.Categories).SingleAsync();
		profile.Categories.Should().ContainSingle()
			   .Which.Should().Match<Shared.Category>(category => category.Id == hjemmeskole.Id &&
																 category.Name == "Hjemmeundervisning");
	}

	// The shared database is created from the model, without migrations
	private JordnaerDbContext CreateContextForNewDatabase()
	{
		var connectionString = new SqlConnectionStringBuilder(sqlServerContainer.Container.GetConnectionString())
		{
			InitialCatalog = $"CategoryMigration-{Guid.NewGuid()}"
		}.ConnectionString;

		return new JordnaerDbContext(new DbContextOptionsBuilder<JordnaerDbContext>()
									 .UseSqlServer(connectionString, options => options.UseNetTopologySuite())
									 .Options);
	}
}
