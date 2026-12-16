using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace dotnet_campus_canteen.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261216153049_AddOrderPaymentMethod : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Historical orders predate the payment gate; they were all placed directly (cash-style),
        // so backfill existing rows with Cash to keep them valid. Status is persisted as a string,
        // so this value must match PaymentMethod.Cash's name exactly.
        migrationBuilder.AddColumn<string>(
            name: "PaymentMethod",
            table: "Orders",
            type: "TEXT",
            nullable: false,
            defaultValue: "Cash");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "PaymentMethod",
            table: "Orders");
    }
}
