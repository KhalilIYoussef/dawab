using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dawab.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261206123215_FixCycleSettlementSettledBy : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_CycleSettlements_Users_SettlerId",
            table: "CycleSettlements");

        migrationBuilder.DropIndex(
            name: "IX_CycleSettlements_SettlerId",
            table: "CycleSettlements");

        migrationBuilder.Sql("UPDATE [CycleSettlements] SET [SettledBy] = [SettlerId] WHERE [SettledBy] = '00000000-0000-0000-0000-000000000000' AND [SettlerId] <> '00000000-0000-0000-0000-000000000000'");

        migrationBuilder.DropColumn(
            name: "SettlerId",
            table: "CycleSettlements");

        migrationBuilder.CreateIndex(
            name: "IX_CycleSettlements_SettledBy",
            table: "CycleSettlements",
            column: "SettledBy");

        migrationBuilder.AddForeignKey(
            name: "FK_CycleSettlements_Users_SettledBy",
            table: "CycleSettlements",
            column: "SettledBy",
            principalTable: "Users",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_CycleSettlements_Users_SettledBy",
            table: "CycleSettlements");

        migrationBuilder.DropIndex(
            name: "IX_CycleSettlements_SettledBy",
            table: "CycleSettlements");

        migrationBuilder.AddColumn<Guid>(
            name: "SettlerId",
            table: "CycleSettlements",
            type: "uniqueidentifier",
            nullable: false,
            defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

        migrationBuilder.CreateIndex(
            name: "IX_CycleSettlements_SettlerId",
            table: "CycleSettlements",
            column: "SettlerId");

        migrationBuilder.AddForeignKey(
            name: "FK_CycleSettlements_Users_SettlerId",
            table: "CycleSettlements",
            column: "SettlerId",
            principalTable: "Users",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);
    }
}
