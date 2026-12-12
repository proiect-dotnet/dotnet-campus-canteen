using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace dotnet_campus_canteen.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261202210846_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "DailyMenus",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                MenuDate = table.Column<DateOnly>(type: "TEXT", nullable: false),
                MenuItemIds = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DailyMenus", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "MenuItems",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Price = table.Column<string>(type: "TEXT", nullable: false),
                Name = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                Description = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                ImgUrl = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                Ingredients = table.Column<string>(type: "TEXT", nullable: false),
                ExplicitAllergens = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_MenuItems", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Orders",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                StudentId = table.Column<Guid>(type: "TEXT", nullable: false),
                PickupWindow = table.Column<string>(type: "TEXT", nullable: false),
                Status = table.Column<string>(type: "TEXT", nullable: false),
                ConfirmedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                EstimatedReadyFrom = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                EstimatedReadyTo = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                NoShowAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                _lines = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Orders", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Stocks",
            columns: table => new
            {
                Ingredient = table.Column<string>(type: "TEXT", nullable: false),
                Quantity = table.Column<int>(type: "INTEGER", nullable: false),
                Price = table.Column<decimal>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Stocks", x => x.Ingredient);
            });

        migrationBuilder.CreateTable(
            name: "Students",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                FirstName = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                LastName = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                PhoneNumber = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                OrderHistory = table.Column<string>(type: "TEXT", nullable: false),
                Allergies = table.Column<string>(type: "TEXT", nullable: false),
                PhoneNumberHash = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Students", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "StudentAccounts",
            columns: table => new
            {
                UserId = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                StudentId = table.Column<Guid>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StudentAccounts", x => x.UserId);
                table.ForeignKey(
                    name: "FK_StudentAccounts_Students_StudentId",
                    column: x => x.StudentId,
                    principalTable: "Students",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.InsertData(
            table: "Stocks",
            columns: new[] { "Ingredient", "Price", "Quantity" },
            values: new object[,]
            {
                { "BeefPatty", 10.00m, 50 },
                { "Bread", 3.00m, 50 },
                { "Bun", 2.00m, 80 },
                { "Cheese", 5.00m, 60 },
                { "Chicken", 12.00m, 40 },
                { "Egg", 1.50m, 120 },
                { "Ketchup", 1.50m, 200 },
                { "Lettuce", 2.00m, 30 },
                { "Mayo", 1.50m, 150 },
                { "Potato", 2.50m, 100 },
                { "Rice", 4.00m, 90 },
                { "Tomato", 3.50m, 45 }
            });

        migrationBuilder.CreateIndex(
            name: "IX_DailyMenus_Id",
            table: "DailyMenus",
            column: "Id");

        migrationBuilder.CreateIndex(
            name: "IX_DailyMenus_MenuDate",
            table: "DailyMenus",
            column: "MenuDate");

        migrationBuilder.CreateIndex(
            name: "IX_MenuItems_Id",
            table: "MenuItems",
            column: "Id");

        migrationBuilder.CreateIndex(
            name: "IX_MenuItems_Name",
            table: "MenuItems",
            column: "Name");

        migrationBuilder.CreateIndex(
            name: "IX_Orders_Id",
            table: "Orders",
            column: "Id");

        migrationBuilder.CreateIndex(
            name: "IX_Orders_Status",
            table: "Orders",
            column: "Status");

        migrationBuilder.CreateIndex(
            name: "IX_Orders_StudentId",
            table: "Orders",
            column: "StudentId");

        migrationBuilder.CreateIndex(
            name: "IX_StudentAccounts_StudentId",
            table: "StudentAccounts",
            column: "StudentId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Students_Id",
            table: "Students",
            column: "Id");

        migrationBuilder.CreateIndex(
            name: "IX_Students_LastName",
            table: "Students",
            column: "LastName");

        migrationBuilder.CreateIndex(
            name: "IX_Students_PhoneNumberHash",
            table: "Students",
            column: "PhoneNumberHash");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "DailyMenus");

        migrationBuilder.DropTable(
            name: "MenuItems");

        migrationBuilder.DropTable(
            name: "Orders");

        migrationBuilder.DropTable(
            name: "Stocks");

        migrationBuilder.DropTable(
            name: "StudentAccounts");

        migrationBuilder.DropTable(
            name: "Students");
    }
}
