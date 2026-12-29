using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Jordnaer.Migrations;

/// <inheritdoc />
public partial class AddGroupInviteLink : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "RejectedByGroup",
            table: "GroupMemberships",
            type: "bit",
            nullable: false,
            defaultValue: false);

        // 3 is Rejected. A request (1) that was changed after it was created comes from someone who left or was rejected,
        // and we can't tell which. EXEC, because the idempotent script is parsed before the column exists.
        migrationBuilder.Sql("""
            EXEC(N'
            UPDATE [GroupMemberships]
            SET [RejectedByGroup] = 1
            WHERE [MembershipStatus] = 3
               OR ([MembershipStatus] = 1 AND [UserInitiatedMembership] = 1
                   AND [LastUpdatedUtc] > DATEADD(second, 1, [CreatedUtc]));
            ');
            """);

        migrationBuilder.CreateTable(
            name: "GroupInviteLinks",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                GroupId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Token = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                CreatedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                ExpiresAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevokedUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                UseCount = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_GroupInviteLinks", x => x.Id);
                table.ForeignKey(
                    name: "FK_GroupInviteLinks_Groups_GroupId",
                    column: x => x.GroupId,
                    principalTable: "Groups",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_GroupInviteLinks_UserProfiles_CreatedByUserId",
                    column: x => x.CreatedByUserId,
                    principalTable: "UserProfiles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.CreateIndex(
            name: "IX_GroupInviteLinks_CreatedByUserId",
            table: "GroupInviteLinks",
            column: "CreatedByUserId");

        migrationBuilder.CreateIndex(
            name: "IX_GroupInviteLinks_GroupId",
            table: "GroupInviteLinks",
            column: "GroupId");

        migrationBuilder.CreateIndex(
            name: "IX_GroupInviteLinks_Token",
            table: "GroupInviteLinks",
            column: "Token",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "GroupInviteLinks");

        migrationBuilder.DropColumn(
            name: "RejectedByGroup",
            table: "GroupMemberships");
    }
}
