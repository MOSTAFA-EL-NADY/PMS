using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PMS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SalesLineUnitCost : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsCostEstimated",
                table: "SalesOrderLines",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "UnitCost",
                table: "SalesOrderLines",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            // Lines sold before costs were recorded take the variant's current cost, flagged as an
            // estimate so reports can say their margin is approximate.
            migrationBuilder.Sql("""
                UPDATE "SalesOrderLines" AS l
                SET "UnitCost" = v."CostPrice", "IsCostEstimated" = TRUE
                FROM "ProductVariants" AS v
                WHERE v."TenantID" = l."TenantID" AND v."Id" = l."VariantId";
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsCostEstimated",
                table: "SalesOrderLines");

            migrationBuilder.DropColumn(
                name: "UnitCost",
                table: "SalesOrderLines");
        }
    }
}
