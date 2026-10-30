using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PMS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSaleVoid : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "VoidReason",
                table: "SalesOrders",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "VoidedAt",
                table: "SalesOrders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "VoidedByUserId",
                table: "SalesOrders",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                table: "SalesOrders",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrders_TenantID_VoidedByUserId",
                table: "SalesOrders",
                columns: new[] { "TenantID", "VoidedByUserId" });

            migrationBuilder.AddForeignKey(
                name: "FK_SalesOrders_Users_TenantID_VoidedByUserId",
                table: "SalesOrders",
                columns: new[] { "TenantID", "VoidedByUserId" },
                principalTable: "Users",
                principalColumns: new[] { "TenantID", "Id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_SalesOrders_Users_TenantID_VoidedByUserId",
                table: "SalesOrders");

            migrationBuilder.DropIndex(
                name: "IX_SalesOrders_TenantID_VoidedByUserId",
                table: "SalesOrders");

            migrationBuilder.DropColumn(
                name: "VoidReason",
                table: "SalesOrders");

            migrationBuilder.DropColumn(
                name: "VoidedAt",
                table: "SalesOrders");

            migrationBuilder.DropColumn(
                name: "VoidedByUserId",
                table: "SalesOrders");

            migrationBuilder.DropColumn(
                name: "xmin",
                table: "SalesOrders");
        }
    }
}
