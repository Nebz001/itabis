using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SitesLend.Api.Migrations
{
    /// <summary>
    /// Brings AssetCategories and AssetUnits in line with docs/erd.md (ERD v2).
    /// Hand edited after generation: new required columns are filled before they become NOT NULL,
    /// and the two expression indexes are created with SQL (EF Core and Npgsql cannot describe them).
    /// </summary>
    /// <inheritdoc />
    public partial class AlignWithErdV2 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The two plain unique indexes are replaced by the expression indexes at the end of this method.
            migrationBuilder.DropIndex(
                name: "IX_AssetUnits_AssetTag",
                table: "AssetUnits");

            migrationBuilder.DropIndex(
                name: "IX_AssetCategories_Name",
                table: "AssetCategories");

            // AssetUnits.Name: add as optional, fill existing rows with their tag (never empty, unique,
            // at most 30 characters, clearly a placeholder), then make it required.
            migrationBuilder.AddColumn<string>(
                name: "Name",
                table: "AssetUnits",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.Sql("UPDATE \"AssetUnits\" SET \"Name\" = \"AssetTag\" WHERE \"Name\" IS NULL;");

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "AssetUnits",
                type: "character varying(120)",
                maxLength: 120,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(120)",
                oldMaxLength: 120,
                oldNullable: true);

            // AssetCategories.CreatedAt: add as optional, fill existing rows with the time of this migration
            // (the real creation time is unknown), then make it required. No default is left on the column.
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CreatedAt",
                table: "AssetCategories",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.Sql("UPDATE \"AssetCategories\" SET \"CreatedAt\" = now() WHERE \"CreatedAt\" IS NULL;");

            migrationBuilder.AlterColumn<DateTimeOffset>(
                name: "CreatedAt",
                table: "AssetCategories",
                type: "timestamp with time zone",
                nullable: false,
                oldClrType: typeof(DateTimeOffset),
                oldType: "timestamp with time zone",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_AssetUnits_State",
                table: "AssetUnits",
                column: "State");

            migrationBuilder.AddCheckConstraint(
                name: "CK_AssetUnits_Condition",
                table: "AssetUnits",
                sql: "\"Condition\" IN ('Good', 'Fair', 'Damaged')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_AssetUnits_State",
                table: "AssetUnits",
                sql: "\"State\" IN ('Available', 'Reserved', 'Assigned', 'UnderRepair', 'Archived')");

            // ERD 6.1: one tag per unit ignoring case, and one name per active category ignoring case.
            migrationBuilder.Sql(
                "CREATE UNIQUE INDEX \"UX_AssetUnits_AssetTag_Upper\" ON \"AssetUnits\" (upper(\"AssetTag\"));");

            migrationBuilder.Sql(
                "CREATE UNIQUE INDEX \"UX_AssetCategories_Name_Lower_Active\" ON \"AssetCategories\" (lower(\"Name\")) WHERE \"IsActive\";");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Remove the expression indexes first. The old plain indexes are recreated once, at the end.
            migrationBuilder.Sql("DROP INDEX \"UX_AssetCategories_Name_Lower_Active\";");

            migrationBuilder.Sql("DROP INDEX \"UX_AssetUnits_AssetTag_Upper\";");

            migrationBuilder.DropIndex(
                name: "IX_AssetUnits_State",
                table: "AssetUnits");

            migrationBuilder.DropCheckConstraint(
                name: "CK_AssetUnits_Condition",
                table: "AssetUnits");

            migrationBuilder.DropCheckConstraint(
                name: "CK_AssetUnits_State",
                table: "AssetUnits");

            migrationBuilder.DropColumn(
                name: "Name",
                table: "AssetUnits");

            migrationBuilder.DropColumn(
                name: "CreatedAt",
                table: "AssetCategories");

            migrationBuilder.CreateIndex(
                name: "IX_AssetUnits_AssetTag",
                table: "AssetUnits",
                column: "AssetTag",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AssetCategories_Name",
                table: "AssetCategories",
                column: "Name",
                unique: true);
        }
    }
}
