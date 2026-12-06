using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dawab.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261206093447_AddCycleBreederContractDocuments : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "ContractNumber",
            table: "Cycles",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: true);

        migrationBuilder.CreateTable(
            name: "CycleContractDocuments",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CycleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                PageNumber = table.Column<int>(type: "int", nullable: false),
                FileUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CycleContractDocuments", x => x.Id);
                table.ForeignKey(
                    name: "FK_CycleContractDocuments_Cycles_CycleId",
                    column: x => x.CycleId,
                    principalTable: "Cycles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_CycleContractDocuments_CycleId_PageNumber",
            table: "CycleContractDocuments",
            columns: new[] { "CycleId", "PageNumber" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "CycleContractDocuments");

        migrationBuilder.DropColumn(
            name: "ContractNumber",
            table: "Cycles");
    }
}
