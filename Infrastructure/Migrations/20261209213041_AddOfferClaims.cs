using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace dotnet_campus_canteen.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261209213041_AddOfferClaims : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "OfferClaims",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                SourceOrderId = table.Column<Guid>(type: "TEXT", nullable: false),
                SourceLineId = table.Column<Guid>(type: "TEXT", nullable: false),
                MenuItemId = table.Column<Guid>(type: "TEXT", nullable: false),
                Quantity = table.Column<int>(type: "INTEGER", nullable: false),
                ClaimedByStudentId = table.Column<Guid>(type: "TEXT", nullable: false),
                OriginalPrice = table.Column<decimal>(type: "TEXT", nullable: false),
                OfferPrice = table.Column<decimal>(type: "TEXT", nullable: false),
                Currency = table.Column<string>(type: "TEXT", nullable: false),
                ClaimedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                Status = table.Column<string>(type: "TEXT", nullable: false),
                PickedUpAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                Version = table.Column<int>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OfferClaims", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_OfferClaims_ClaimedByStudentId",
            table: "OfferClaims",
            column: "ClaimedByStudentId");

        migrationBuilder.CreateIndex(
            name: "IX_OfferClaims_SourceLineId",
            table: "OfferClaims",
            column: "SourceLineId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_OfferClaims_SourceOrderId",
            table: "OfferClaims",
            column: "SourceOrderId");

        migrationBuilder.CreateIndex(
            name: "IX_OfferClaims_Status",
            table: "OfferClaims",
            column: "Status");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "OfferClaims");
    }
}
