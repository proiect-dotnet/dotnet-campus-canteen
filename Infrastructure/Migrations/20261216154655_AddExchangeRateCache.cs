using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace dotnet_campus_canteen.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261216154655_AddExchangeRateCache : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "CachedExchangeRates",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Base = table.Column<string>(type: "TEXT", nullable: false),
                Quote = table.Column<string>(type: "TEXT", nullable: false),
                RatePerBaseUnit = table.Column<decimal>(type: "TEXT", nullable: false),
                FetchedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CachedExchangeRates", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_CachedExchangeRates_Base_Quote",
            table: "CachedExchangeRates",
            columns: new[] { "Base", "Quote" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "CachedExchangeRates");
    }
}
