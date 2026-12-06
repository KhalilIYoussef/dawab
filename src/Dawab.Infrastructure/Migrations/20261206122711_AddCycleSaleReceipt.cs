using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dawab.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261206122711_AddCycleSaleReceipt : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "SaleReceiptFileUrl",
            table: "CycleSettlements",
            type: "nvarchar(max)",
            nullable: false,
            defaultValue: "");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "SaleReceiptFileUrl",
            table: "CycleSettlements");
    }
}
