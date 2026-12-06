using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dawab.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261206094928_GenerateCycleContractNumbers : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            WITH DuplicateContractNumbers AS
            (
                SELECT Id, ROW_NUMBER() OVER (PARTITION BY ContractNumber ORDER BY Id) AS DuplicateRank
                FROM Cycles
                WHERE ContractNumber IS NOT NULL AND LTRIM(RTRIM(ContractNumber)) <> ''
            )
            UPDATE cycle
            SET ContractNumber = CONCAT('DW-', YEAR(SYSUTCDATETIME()), '-', REPLACE(CONVERT(varchar(36), NEWID()), '-', ''))
            FROM Cycles AS cycle
            INNER JOIN DuplicateContractNumbers AS duplicate ON duplicate.Id = cycle.Id
            WHERE duplicate.DuplicateRank > 1;

            UPDATE Cycles
            SET ContractNumber = CONCAT('DW-', YEAR(SYSUTCDATETIME()), '-', REPLACE(CONVERT(varchar(36), NEWID()), '-', ''))
            WHERE ContractNumber IS NULL OR LTRIM(RTRIM(ContractNumber)) = '';
            """);

        migrationBuilder.AlterColumn<string>(
            name: "ContractNumber",
            table: "Cycles",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: false,
            defaultValueSql: "CONCAT('DW-', YEAR(SYSUTCDATETIME()), '-', REPLACE(CONVERT(varchar(36), NEWID()), '-', ''))",
            oldClrType: typeof(string),
            oldType: "nvarchar(50)",
            oldMaxLength: 50,
            oldNullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_Cycles_ContractNumber",
            table: "Cycles",
            column: "ContractNumber",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Cycles_ContractNumber",
            table: "Cycles");

        migrationBuilder.AlterColumn<string>(
            name: "ContractNumber",
            table: "Cycles",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: true,
            oldClrType: typeof(string),
            oldType: "nvarchar(50)",
            oldMaxLength: 50,
            oldDefaultValueSql: "CONCAT('DW-', YEAR(SYSUTCDATETIME()), '-', REPLACE(CONVERT(varchar(36), NEWID()), '-', ''))");
    }
}
