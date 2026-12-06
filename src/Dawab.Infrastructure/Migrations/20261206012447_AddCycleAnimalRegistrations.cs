using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dawab.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261206012447_AddCycleAnimalRegistrations : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "CycleAnimalRegistrations",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CycleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                RegistrationNumber = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CycleAnimalRegistrations", x => x.Id);
                table.ForeignKey(
                    name: "FK_CycleAnimalRegistrations_Cycles_CycleId",
                    column: x => x.CycleId,
                    principalTable: "Cycles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_CycleAnimalRegistrations_CycleId",
            table: "CycleAnimalRegistrations",
            column: "CycleId");

        migrationBuilder.CreateIndex(
            name: "IX_CycleAnimalRegistrations_RegistrationNumber",
            table: "CycleAnimalRegistrations",
            column: "RegistrationNumber",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "CycleAnimalRegistrations");
    }
}
