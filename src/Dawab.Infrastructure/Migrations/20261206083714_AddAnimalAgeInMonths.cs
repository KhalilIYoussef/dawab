using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dawab.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261206083714_AddAnimalAgeInMonths : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "AgeInMonths",
            table: "CycleAnimalRegistrations",
            type: "int",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "AgeInMonths",
            table: "CycleAnimalRegistrations");
    }
}
