using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace dotnet_campus_canteen.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261216201136_AddLoyaltyRewards : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<decimal>(
            name: "DiscountAmount",
            table: "Orders",
            type: "TEXT",
            nullable: true);

        migrationBuilder.AddColumn<long>(
            name: "RedeemedPoints",
            table: "Orders",
            type: "INTEGER",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "RewardCode",
            table: "Orders",
            type: "TEXT",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "LoyaltyAccounts",
            columns: table => new
            {
                StudentId = table.Column<Guid>(type: "TEXT", nullable: false),
                PointsBalance = table.Column<long>(type: "INTEGER", nullable: false),
                LifetimeEarnedPoints = table.Column<long>(type: "INTEGER", nullable: false),
                MultiplierResetActive = table.Column<bool>(type: "INTEGER", nullable: false),
                Version = table.Column<int>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_LoyaltyAccounts", x => x.StudentId);
            });

        migrationBuilder.CreateTable(
            name: "LoyaltyTransactions",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                StudentId = table.Column<Guid>(type: "TEXT", nullable: false),
                ReferenceType = table.Column<string>(type: "TEXT", nullable: false),
                ReferenceId = table.Column<Guid>(type: "TEXT", nullable: false),
                TransactionType = table.Column<string>(type: "TEXT", nullable: false),
                PointsDelta = table.Column<long>(type: "INTEGER", nullable: false),
                Description = table.Column<string>(type: "TEXT", nullable: true),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_LoyaltyTransactions", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_LoyaltyTransactions_ReferenceType_ReferenceId_TransactionType",
            table: "LoyaltyTransactions",
            columns: new[] { "ReferenceType", "ReferenceId", "TransactionType" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_LoyaltyTransactions_StudentId",
            table: "LoyaltyTransactions",
            column: "StudentId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "LoyaltyAccounts");

        migrationBuilder.DropTable(
            name: "LoyaltyTransactions");

        migrationBuilder.DropColumn(
            name: "DiscountAmount",
            table: "Orders");

        migrationBuilder.DropColumn(
            name: "RedeemedPoints",
            table: "Orders");

        migrationBuilder.DropColumn(
            name: "RewardCode",
            table: "Orders");
    }
}
