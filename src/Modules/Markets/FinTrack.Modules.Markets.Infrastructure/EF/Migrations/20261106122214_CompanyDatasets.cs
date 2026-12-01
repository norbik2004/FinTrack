using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinTrack.Modules.Markets.Infrastructure.EF.Migrations
{
    /// <inheritdoc />
    public partial class CompanyDatasets : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "DividendYield",
                table: "listings",
                type: "TEXT",
                precision: 18,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "DividendsLoadedAtUtc",
                table: "listings",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "FinancialsLoadedAtUtc",
                table: "listings",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "MarketCap",
                table: "listings",
                type: "TEXT",
                precision: 20,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "PricesLoadedAtUtc",
                table: "listings",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ProfileLoadedAtUtc",
                table: "listings",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "SplitsLoadedAtUtc",
                table: "listings",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "TrailingPe",
                table: "listings",
                type: "TEXT",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "Volume",
                table: "listings",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "WeekHigh",
                table: "listings",
                type: "TEXT",
                precision: 18,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "WeekLow",
                table: "listings",
                type: "TEXT",
                precision: 18,
                scale: 6,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "dividend_payments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    ListingId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ExDate = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    Amount = table.Column<decimal>(type: "TEXT", precision: 18, scale: 6, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_dividend_payments", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "financial_facts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    ListingId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Statement = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    Line = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                    PeriodEnd = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    Amount = table.Column<decimal>(type: "TEXT", precision: 20, scale: 2, nullable: true),
                    Currency = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_financial_facts", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "share_splits",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    ListingId = table.Column<Guid>(type: "TEXT", nullable: false),
                    SplitDate = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    BeforeSplit = table.Column<decimal>(type: "TEXT", precision: 18, scale: 6, nullable: false),
                    AfterSplit = table.Column<decimal>(type: "TEXT", precision: 18, scale: 6, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_share_splits", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_dividend_payments_ListingId_ExDate",
                table: "dividend_payments",
                columns: new[] { "ListingId", "ExDate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_financial_facts_ListingId_Statement_Line_PeriodEnd",
                table: "financial_facts",
                columns: new[] { "ListingId", "Statement", "Line", "PeriodEnd" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_share_splits_ListingId_SplitDate",
                table: "share_splits",
                columns: new[] { "ListingId", "SplitDate" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "dividend_payments");

            migrationBuilder.DropTable(
                name: "financial_facts");

            migrationBuilder.DropTable(
                name: "share_splits");

            migrationBuilder.DropColumn(
                name: "DividendYield",
                table: "listings");

            migrationBuilder.DropColumn(
                name: "DividendsLoadedAtUtc",
                table: "listings");

            migrationBuilder.DropColumn(
                name: "FinancialsLoadedAtUtc",
                table: "listings");

            migrationBuilder.DropColumn(
                name: "MarketCap",
                table: "listings");

            migrationBuilder.DropColumn(
                name: "PricesLoadedAtUtc",
                table: "listings");

            migrationBuilder.DropColumn(
                name: "ProfileLoadedAtUtc",
                table: "listings");

            migrationBuilder.DropColumn(
                name: "SplitsLoadedAtUtc",
                table: "listings");

            migrationBuilder.DropColumn(
                name: "TrailingPe",
                table: "listings");

            migrationBuilder.DropColumn(
                name: "Volume",
                table: "listings");

            migrationBuilder.DropColumn(
                name: "WeekHigh",
                table: "listings");

            migrationBuilder.DropColumn(
                name: "WeekLow",
                table: "listings");
        }
    }
}
