using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dawab.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261206035253_ConvertBarnInsuranceCostToRate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.RenameColumn(
            name: "DefaultBarnInsuranceCost",
            table: "Animals",
            newName: "DefaultBarnInsuranceRate");

        migrationBuilder.Sql("UPDATE [Animals] SET [DefaultBarnInsuranceRate] = 2.25");

        migrationBuilder.AlterColumn<decimal>(
            name: "DefaultBarnInsuranceRate",
            table: "Animals",
            type: "decimal(5,2)",
            precision: 5,
            scale: 2,
            nullable: false,
            oldClrType: typeof(decimal),
            oldType: "decimal(18,2)",
            oldPrecision: 18,
            oldScale: 2);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("UPDATE [Animals] SET [DefaultBarnInsuranceRate] = 750");

        migrationBuilder.AlterColumn<decimal>(
            name: "DefaultBarnInsuranceRate",
            table: "Animals",
            type: "decimal(18,2)",
            precision: 18,
            scale: 2,
            nullable: false,
            oldClrType: typeof(decimal),
            oldType: "decimal(5,2)",
            oldPrecision: 5,
            oldScale: 2);

        migrationBuilder.RenameColumn(
            name: "DefaultBarnInsuranceRate",
            table: "Animals",
            newName: "DefaultBarnInsuranceCost");
    }
}
