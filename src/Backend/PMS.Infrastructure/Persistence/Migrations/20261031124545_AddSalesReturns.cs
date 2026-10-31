using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PMS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSalesReturns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "LastReturnNumber",
                table: "Stores",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<decimal>(
                name: "RefundedTotal",
                table: "SalesOrders",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddUniqueConstraint(
                name: "AK_SalesOrderLines_TenantID_Id",
                table: "SalesOrderLines",
                columns: new[] { "TenantID", "Id" });

            migrationBuilder.CreateTable(
                name: "Returns",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantID = table.Column<Guid>(type: "uuid", nullable: false),
                    OriginalOrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    StoreId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    ReturnNumber = table.Column<long>(type: "bigint", nullable: false),
                    ReturnDateTime = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Reason = table.Column<int>(type: "integer", nullable: false),
                    Note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    RefundMethod = table.Column<int>(type: "integer", nullable: false),
                    RefundTotal = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Returns", x => x.Id);
                    table.UniqueConstraint("AK_Returns_TenantID_Id", x => new { x.TenantID, x.Id });
                    table.CheckConstraint("CK_Returns_RefundTotal", "\"RefundTotal\" >= 0");
                    table.ForeignKey(
                        name: "FK_Returns_SalesOrders_TenantID_OriginalOrderId",
                        columns: x => new { x.TenantID, x.OriginalOrderId },
                        principalTable: "SalesOrders",
                        principalColumns: new[] { "TenantID", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Returns_Stores_TenantID_StoreId",
                        columns: x => new { x.TenantID, x.StoreId },
                        principalTable: "Stores",
                        principalColumns: new[] { "TenantID", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Returns_Users_TenantID_UserId",
                        columns: x => new { x.TenantID, x.UserId },
                        principalTable: "Users",
                        principalColumns: new[] { "TenantID", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReturnLines",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantID = table.Column<Guid>(type: "uuid", nullable: false),
                    ReturnId = table.Column<Guid>(type: "uuid", nullable: false),
                    OriginalLineId = table.Column<Guid>(type: "uuid", nullable: false),
                    VariantId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProductName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Sku = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Quantity = table.Column<int>(type: "integer", nullable: false),
                    RefundAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Condition = table.Column<int>(type: "integer", nullable: false),
                    Restock = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReturnLines", x => x.Id);
                    table.CheckConstraint("CK_ReturnLines_Quantity", "\"Quantity\" > 0");
                    table.CheckConstraint("CK_ReturnLines_RefundAmount", "\"RefundAmount\" >= 0");
                    table.ForeignKey(
                        name: "FK_ReturnLines_ProductVariants_TenantID_VariantId",
                        columns: x => new { x.TenantID, x.VariantId },
                        principalTable: "ProductVariants",
                        principalColumns: new[] { "TenantID", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReturnLines_Returns_TenantID_ReturnId",
                        columns: x => new { x.TenantID, x.ReturnId },
                        principalTable: "Returns",
                        principalColumns: new[] { "TenantID", "Id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ReturnLines_SalesOrderLines_TenantID_OriginalLineId",
                        columns: x => new { x.TenantID, x.OriginalLineId },
                        principalTable: "SalesOrderLines",
                        principalColumns: new[] { "TenantID", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ReturnLines_TenantID_OriginalLineId",
                table: "ReturnLines",
                columns: new[] { "TenantID", "OriginalLineId" });

            migrationBuilder.CreateIndex(
                name: "IX_ReturnLines_TenantID_ReturnId",
                table: "ReturnLines",
                columns: new[] { "TenantID", "ReturnId" });

            migrationBuilder.CreateIndex(
                name: "IX_ReturnLines_TenantID_VariantId",
                table: "ReturnLines",
                columns: new[] { "TenantID", "VariantId" });

            migrationBuilder.CreateIndex(
                name: "IX_Returns_TenantID_OriginalOrderId",
                table: "Returns",
                columns: new[] { "TenantID", "OriginalOrderId" });

            migrationBuilder.CreateIndex(
                name: "IX_Returns_TenantID_ReturnDateTime",
                table: "Returns",
                columns: new[] { "TenantID", "ReturnDateTime" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_Returns_TenantID_StoreId_ReturnNumber",
                table: "Returns",
                columns: new[] { "TenantID", "StoreId", "ReturnNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Returns_TenantID_UserId",
                table: "Returns",
                columns: new[] { "TenantID", "UserId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ReturnLines");

            migrationBuilder.DropTable(
                name: "Returns");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_SalesOrderLines_TenantID_Id",
                table: "SalesOrderLines");

            migrationBuilder.DropColumn(
                name: "LastReturnNumber",
                table: "Stores");

            migrationBuilder.DropColumn(
                name: "RefundedTotal",
                table: "SalesOrders");
        }
    }
}
