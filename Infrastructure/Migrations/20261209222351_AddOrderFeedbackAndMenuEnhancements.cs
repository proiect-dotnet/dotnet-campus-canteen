using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace dotnet_campus_canteen.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261209222351_AddOrderFeedbackAndMenuEnhancements : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "CustomAllergies",
            table: "Students",
            type: "TEXT",
            nullable: false,
            defaultValueSql: "'[]'");

        migrationBuilder.AddColumn<string>(
            name: "CustomAllergens",
            table: "MenuItems",
            type: "TEXT",
            nullable: false,
            defaultValueSql: "'[]'");

        migrationBuilder.AddColumn<string>(
            name: "DietaryTags",
            table: "MenuItems",
            type: "TEXT",
            nullable: false,
            defaultValueSql: "'[]'");

        migrationBuilder.CreateTable(
            name: "OrderFeedbacks",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                OrderId = table.Column<Guid>(type: "TEXT", nullable: false),
                StudentId = table.Column<Guid>(type: "TEXT", nullable: false),
                Score = table.Column<int>(type: "INTEGER", nullable: false),
                Comment = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OrderFeedbacks", x => x.Id);
                table.ForeignKey(
                    name: "FK_OrderFeedbacks_Orders_OrderId",
                    column: x => x.OrderId,
                    principalTable: "Orders",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_OrderFeedbacks_CreatedAt",
            table: "OrderFeedbacks",
            column: "CreatedAt");

        migrationBuilder.CreateIndex(
            name: "IX_OrderFeedbacks_OrderId",
            table: "OrderFeedbacks",
            column: "OrderId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_OrderFeedbacks_StudentId",
            table: "OrderFeedbacks",
            column: "StudentId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "OrderFeedbacks");

        migrationBuilder.DropColumn(
            name: "CustomAllergies",
            table: "Students");

        migrationBuilder.DropColumn(
            name: "CustomAllergens",
            table: "MenuItems");

        migrationBuilder.DropColumn(
            name: "DietaryTags",
            table: "MenuItems");
    }
}
