using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinTrack.Modules.Markets.Infrastructure.EF.Migrations
{
    /// <inheritdoc />
    public partial class IntegrateSymbolCatalog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "CatalogRunId",
                table: "listings",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "listings",
                type: "INTEGER",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "QuoteType",
                table: "listings",
                type: "TEXT",
                maxLength: 32,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "IX_listings_IsActive",
                table: "listings",
                column: "IsActive");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_listings_IsActive",
                table: "listings");

            migrationBuilder.DropColumn(
                name: "CatalogRunId",
                table: "listings");

            migrationBuilder.DropColumn(
                name: "IsActive",
                table: "listings");

            migrationBuilder.DropColumn(
                name: "QuoteType",
                table: "listings");
        }
    }
}
