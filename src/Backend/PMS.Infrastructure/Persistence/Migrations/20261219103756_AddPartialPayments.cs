using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PMS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPartialPayments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Returns_PointsRefund",
                table: "Returns");

            migrationBuilder.AddColumn<decimal>(
                name: "BalanceDue",
                table: "SalesOrders",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "PaidTotal",
                table: "SalesOrders",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "CreditedToBalance",
                table: "Returns",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            // Every sale so far was paid in full: what it was paid is the sum of its payments.
            migrationBuilder.Sql("""
                UPDATE "SalesOrders" o
                SET "PaidTotal" = COALESCE((SELECT SUM(p."Amount") FROM "Payments" p
                                            WHERE p."TenantID" = o."TenantID" AND p."OrderId" = o."Id"), 0),
                    "BalanceDue" = 0;
                """);

            // The new permission for the roles that start with it (DefaultRolePermissions as of this
            // change): owners and managers, and cashiers — taking what a customer owes is taking money.
            migrationBuilder.Sql("""
                INSERT INTO "RolePermissions" ("TenantID", "RoleId", "PermissionKey")
                SELECT r."TenantID", r."Id", 'sales.collect'
                FROM "Roles" r
                WHERE r."Code" IN ('Admin', 'Manager', 'Cashier')
                ON CONFLICT DO NOTHING;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrders_TenantID_BalanceDue_Open",
                table: "SalesOrders",
                columns: new[] { "TenantID", "TransactionDateTime" },
                descending: new[] { false, true },
                filter: "\"BalanceDue\" > 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_SalesOrders_Balance",
                table: "SalesOrders",
                sql: "\"PaidTotal\" >= 0 AND \"BalanceDue\" >= 0 AND \"BalanceDue\" <= \"TotalAmount\"");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Returns_PointsRefund",
                table: "Returns",
                sql: "\"PointsRefunded\" >= 0 AND \"PointsRefundValue\" >= 0 AND \"CreditedToBalance\" >= 0 AND \"PointsRefundValue\" + \"CreditedToBalance\" <= \"RefundTotal\"");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""DELETE FROM "RolePermissions" WHERE "PermissionKey" = 'sales.collect';""");

            migrationBuilder.DropIndex(
                name: "IX_SalesOrders_TenantID_BalanceDue_Open",
                table: "SalesOrders");

            migrationBuilder.DropCheckConstraint(
                name: "CK_SalesOrders_Balance",
                table: "SalesOrders");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Returns_PointsRefund",
                table: "Returns");

            migrationBuilder.DropColumn(
                name: "BalanceDue",
                table: "SalesOrders");

            migrationBuilder.DropColumn(
                name: "PaidTotal",
                table: "SalesOrders");

            migrationBuilder.DropColumn(
                name: "CreditedToBalance",
                table: "Returns");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Returns_PointsRefund",
                table: "Returns",
                sql: "\"PointsRefunded\" >= 0 AND \"PointsRefundValue\" >= 0 AND \"PointsRefundValue\" <= \"RefundTotal\"");
        }
    }
}
