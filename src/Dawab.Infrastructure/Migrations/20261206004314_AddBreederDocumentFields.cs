using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dawab.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261206004314_AddBreederDocumentFields : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "AgriculturalCardUrl",
            table: "KycDocuments",
            type: "nvarchar(max)",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "FarmDocumentsUrl",
            table: "KycDocuments",
            type: "nvarchar(max)",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "AgriculturalCardUrl",
            table: "BreederProfiles",
            type: "nvarchar(max)",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "ContractUrl",
            table: "BreederProfiles",
            type: "nvarchar(max)",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "FarmDocumentsUrl",
            table: "BreederProfiles",
            type: "nvarchar(max)",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "AgriculturalCardUrl",
            table: "KycDocuments");

        migrationBuilder.DropColumn(
            name: "FarmDocumentsUrl",
            table: "KycDocuments");

        migrationBuilder.DropColumn(
            name: "AgriculturalCardUrl",
            table: "BreederProfiles");

        migrationBuilder.DropColumn(
            name: "ContractUrl",
            table: "BreederProfiles");

        migrationBuilder.DropColumn(
            name: "FarmDocumentsUrl",
            table: "BreederProfiles");
    }
}
