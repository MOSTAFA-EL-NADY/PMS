using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PMS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPaymentReceivedBy : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ReceivedByUserId",
                table: "Payments",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            // Existing payments: nothing recorded who took them, so they count for the sale's cashier
            // (a balance collected earlier by someone else counts for the seller). Then no default:
            // every new payment names its user.
            migrationBuilder.Sql(
                """
                UPDATE "Payments" AS p SET "ReceivedByUserId" = o."CashierUserId"
                FROM "SalesOrders" AS o
                WHERE o."TenantID" = p."TenantID" AND o."Id" = p."OrderId";
                ALTER TABLE "Payments" ALTER COLUMN "ReceivedByUserId" DROP DEFAULT;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_Payments_TenantID_ReceivedByUserId_PaidAt",
                table: "Payments",
                columns: new[] { "TenantID", "ReceivedByUserId", "PaidAt" });

            migrationBuilder.AddForeignKey(
                name: "FK_Payments_Users_TenantID_ReceivedByUserId",
                table: "Payments",
                columns: new[] { "TenantID", "ReceivedByUserId" },
                principalTable: "Users",
                principalColumns: new[] { "TenantID", "Id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Payments_Users_TenantID_ReceivedByUserId",
                table: "Payments");

            migrationBuilder.DropIndex(
                name: "IX_Payments_TenantID_ReceivedByUserId_PaidAt",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "ReceivedByUserId",
                table: "Payments");
        }
    }
}
