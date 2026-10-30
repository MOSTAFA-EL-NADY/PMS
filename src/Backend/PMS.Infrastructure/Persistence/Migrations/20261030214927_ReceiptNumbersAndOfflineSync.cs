using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PMS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ReceiptNumbersAndOfflineSync : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "LastReceiptNumber",
                table: "Stores",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<long>(
                name: "ReceiptNumber",
                table: "SalesOrders",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<DateTime>(
                name: "SyncedAt",
                table: "SalesOrders",
                type: "timestamp with time zone",
                nullable: true);

            // Number existing sales 1, 2, 3… per store in the order they happened, and start each
            // store's counter after its last one — before the unique index can see the zeros.
            migrationBuilder.Sql("""
                UPDATE "SalesOrders" AS o SET "ReceiptNumber" = n.rn
                FROM (
                    SELECT "Id", row_number() OVER (
                        PARTITION BY "TenantID", "StoreId" ORDER BY "TransactionDateTime", "Id") AS rn
                    FROM "SalesOrders"
                ) AS n
                WHERE o."Id" = n."Id";

                UPDATE "Stores" AS s SET "LastReceiptNumber" = m.last
                FROM (
                    SELECT "TenantID", "StoreId", max("ReceiptNumber") AS last
                    FROM "SalesOrders" GROUP BY "TenantID", "StoreId"
                ) AS m
                WHERE s."TenantID" = m."TenantID" AND s."Id" = m."StoreId";
                """);

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrders_TenantID_StoreId_ReceiptNumber",
                table: "SalesOrders",
                columns: new[] { "TenantID", "StoreId", "ReceiptNumber" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_SalesOrders_TenantID_StoreId_ReceiptNumber",
                table: "SalesOrders");

            migrationBuilder.DropColumn(
                name: "LastReceiptNumber",
                table: "Stores");

            migrationBuilder.DropColumn(
                name: "ReceiptNumber",
                table: "SalesOrders");

            migrationBuilder.DropColumn(
                name: "SyncedAt",
                table: "SalesOrders");
        }
    }
}
