using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace dotnet_campus_canteen.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261209181730_AddConcurrencyTokens : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "Version",
            table: "Stocks",
            type: "INTEGER",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<int>(
            name: "Version",
            table: "Orders",
            type: "INTEGER",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.UpdateData(
            table: "Stocks",
            keyColumn: "Ingredient",
            keyValue: "BeefPatty",
            column: "Version",
            value: 0);

        migrationBuilder.UpdateData(
            table: "Stocks",
            keyColumn: "Ingredient",
            keyValue: "Bread",
            column: "Version",
            value: 0);

        migrationBuilder.UpdateData(
            table: "Stocks",
            keyColumn: "Ingredient",
            keyValue: "Bun",
            column: "Version",
            value: 0);

        migrationBuilder.UpdateData(
            table: "Stocks",
            keyColumn: "Ingredient",
            keyValue: "Cheese",
            column: "Version",
            value: 0);

        migrationBuilder.UpdateData(
            table: "Stocks",
            keyColumn: "Ingredient",
            keyValue: "Chicken",
            column: "Version",
            value: 0);

        migrationBuilder.UpdateData(
            table: "Stocks",
            keyColumn: "Ingredient",
            keyValue: "Egg",
            column: "Version",
            value: 0);

        migrationBuilder.UpdateData(
            table: "Stocks",
            keyColumn: "Ingredient",
            keyValue: "Ketchup",
            column: "Version",
            value: 0);

        migrationBuilder.UpdateData(
            table: "Stocks",
            keyColumn: "Ingredient",
            keyValue: "Lettuce",
            column: "Version",
            value: 0);

        migrationBuilder.UpdateData(
            table: "Stocks",
            keyColumn: "Ingredient",
            keyValue: "Mayo",
            column: "Version",
            value: 0);

        migrationBuilder.UpdateData(
            table: "Stocks",
            keyColumn: "Ingredient",
            keyValue: "Potato",
            column: "Version",
            value: 0);

        migrationBuilder.UpdateData(
            table: "Stocks",
            keyColumn: "Ingredient",
            keyValue: "Rice",
            column: "Version",
            value: 0);

        migrationBuilder.UpdateData(
            table: "Stocks",
            keyColumn: "Ingredient",
            keyValue: "Tomato",
            column: "Version",
            value: 0);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "Version",
            table: "Stocks");

        migrationBuilder.DropColumn(
            name: "Version",
            table: "Orders");
    }
}
