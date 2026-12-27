using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Jordnaer.Migrations;

/// <inheritdoc />
public partial class RenameHjemmeskoleAndAddHjemmepasning : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Renamed in place, so profiles, groups and posts keep the category
        migrationBuilder.Sql("""
            UPDATE [Categories] SET [Name] = N'Hjemmeundervisning'
            WHERE [Name] = N'Hjemmeskole'
                AND NOT EXISTS (SELECT 1 FROM [Categories] WHERE [Name] = N'Hjemmeundervisning');
            """);

        // An empty table is filled by InsertCategoriesAsync, which does nothing if it finds a category
        migrationBuilder.Sql("""
            INSERT INTO [Categories] ([Name], [CreatedUtc])
            SELECT N'Hjemmepasning', SYSUTCDATETIME()
            WHERE EXISTS (SELECT 1 FROM [Categories])
                AND NOT EXISTS (SELECT 1 FROM [Categories] WHERE [Name] = N'Hjemmepasning');
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Hjemmepasning is kept, because removing it would also remove it from everyone who chose it
        migrationBuilder.Sql("""
            UPDATE [Categories] SET [Name] = N'Hjemmeskole'
            WHERE [Name] = N'Hjemmeundervisning'
                AND NOT EXISTS (SELECT 1 FROM [Categories] WHERE [Name] = N'Hjemmeskole');
            """);
    }
}
