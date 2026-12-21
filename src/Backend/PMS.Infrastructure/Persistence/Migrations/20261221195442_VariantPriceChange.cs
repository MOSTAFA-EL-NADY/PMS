using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PMS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class VariantPriceChange : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "PreviousSellingPrice",
                table: "ProductVariants",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "PriceChangedAt",
                table: "ProductVariants",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProductVariants_TenantID_PriceChangedAt",
                table: "ProductVariants",
                columns: new[] { "TenantID", "PriceChangedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ProductVariants_TenantID_PriceChangedAt",
                table: "ProductVariants");

            migrationBuilder.DropColumn(
                name: "PreviousSellingPrice",
                table: "ProductVariants");

            migrationBuilder.DropColumn(
                name: "PriceChangedAt",
                table: "ProductVariants");
        }
    }
}
