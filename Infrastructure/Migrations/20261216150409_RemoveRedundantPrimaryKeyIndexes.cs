using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace dotnet_campus_canteen.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261216150409_RemoveRedundantPrimaryKeyIndexes : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Students_Id",
            table: "Students");

        migrationBuilder.DropIndex(
            name: "IX_Orders_Id",
            table: "Orders");

        migrationBuilder.DropIndex(
            name: "IX_MenuItems_Id",
            table: "MenuItems");

        migrationBuilder.DropIndex(
            name: "IX_DailyMenus_Id",
            table: "DailyMenus");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateIndex(
            name: "IX_Students_Id",
            table: "Students",
            column: "Id");

        migrationBuilder.CreateIndex(
            name: "IX_Orders_Id",
            table: "Orders",
            column: "Id");

        migrationBuilder.CreateIndex(
            name: "IX_MenuItems_Id",
            table: "MenuItems",
            column: "Id");

        migrationBuilder.CreateIndex(
            name: "IX_DailyMenus_Id",
            table: "DailyMenus",
            column: "Id");
    }
}
