using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PMS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPurchaseOrderPayments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "PaidTotal",
                table: "PurchaseOrders",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateTable(
                name: "PurchaseOrderPayments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantID = table.Column<Guid>(type: "uuid", nullable: false),
                    PurchaseOrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    PaidOn = table.Column<DateOnly>(type: "date", nullable: false),
                    Note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    RemovedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    RemovedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PurchaseOrderPayments", x => x.Id);
                    table.CheckConstraint("CK_PurchaseOrderPayments_Amount", "\"Amount\" > 0");
                    table.ForeignKey(
                        name: "FK_PurchaseOrderPayments_PurchaseOrders_TenantID_PurchaseOrder~",
                        columns: x => new { x.TenantID, x.PurchaseOrderId },
                        principalTable: "PurchaseOrders",
                        principalColumns: new[] { "TenantID", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseOrderPayments_Users_TenantID_RemovedByUserId",
                        columns: x => new { x.TenantID, x.RemovedByUserId },
                        principalTable: "Users",
                        principalColumns: new[] { "TenantID", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseOrderPayments_Users_TenantID_UserId",
                        columns: x => new { x.TenantID, x.UserId },
                        principalTable: "Users",
                        principalColumns: new[] { "TenantID", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_PurchaseOrders_PaidTotal",
                table: "PurchaseOrders",
                sql: "\"PaidTotal\" >= 0");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOrderPayments_TenantID_PurchaseOrderId",
                table: "PurchaseOrderPayments",
                columns: new[] { "TenantID", "PurchaseOrderId" });

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOrderPayments_TenantID_RemovedByUserId",
                table: "PurchaseOrderPayments",
                columns: new[] { "TenantID", "RemovedByUserId" });

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOrderPayments_TenantID_UserId",
                table: "PurchaseOrderPayments",
                columns: new[] { "TenantID", "UserId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PurchaseOrderPayments");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PurchaseOrders_PaidTotal",
                table: "PurchaseOrders");

            migrationBuilder.DropColumn(
                name: "PaidTotal",
                table: "PurchaseOrders");
        }
    }
}
