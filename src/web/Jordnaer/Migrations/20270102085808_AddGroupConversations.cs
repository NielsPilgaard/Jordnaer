using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Jordnaer.Migrations;

/// <inheritdoc />
public partial class AddGroupConversations : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "GroupContactId",
            table: "Chats",
            type: "nvarchar(450)",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "GroupId",
            table: "Chats",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_Chats_GroupId_GroupContactId",
            table: "Chats",
            columns: new[] { "GroupId", "GroupContactId" },
            unique: true,
            filter: "[GroupId] IS NOT NULL");

        migrationBuilder.AddForeignKey(
            name: "FK_Chats_Groups_GroupId",
            table: "Chats",
            column: "GroupId",
            principalTable: "Groups",
            principalColumn: "Id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_Chats_Groups_GroupId",
            table: "Chats");

        migrationBuilder.DropIndex(
            name: "IX_Chats_GroupId_GroupContactId",
            table: "Chats");

        migrationBuilder.DropColumn(
            name: "GroupContactId",
            table: "Chats");

        migrationBuilder.DropColumn(
            name: "GroupId",
            table: "Chats");
    }
}
