using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PMS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSalesAndPos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddUniqueConstraint(
                name: "AK_Users_TenantID_Id",
                table: "Users",
                columns: new[] { "TenantID", "Id" });

            migrationBuilder.CreateTable(
                name: "SalesOrders",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantID = table.Column<Guid>(type: "uuid", nullable: false),
                    StoreId = table.Column<Guid>(type: "uuid", nullable: false),
                    CashierUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uuid", nullable: true),
                    TransactionDateTime = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    SubTotal = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    DiscountTotal = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    TaxTotal = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    TotalAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SalesOrders", x => x.Id);
                    table.UniqueConstraint("AK_SalesOrders_TenantID_Id", x => new { x.TenantID, x.Id });
                    table.ForeignKey(
                        name: "FK_SalesOrders_Stores_TenantID_StoreId",
                        columns: x => new { x.TenantID, x.StoreId },
                        principalTable: "Stores",
                        principalColumns: new[] { "TenantID", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SalesOrders_Users_TenantID_CashierUserId",
                        columns: x => new { x.TenantID, x.CashierUserId },
                        principalTable: "Users",
                        principalColumns: new[] { "TenantID", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TaxRates",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantID = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    RatePercent = table.Column<decimal>(type: "numeric(7,4)", precision: 7, scale: 4, nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TaxRates", x => x.Id);
                    table.UniqueConstraint("AK_TaxRates_TenantID_Id", x => new { x.TenantID, x.Id });
                });

            migrationBuilder.CreateTable(
                name: "Payments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantID = table.Column<Guid>(type: "uuid", nullable: false),
                    OrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    Method = table.Column<int>(type: "integer", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    TenderedAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    Reference = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    PaidAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Payments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Payments_SalesOrders_TenantID_OrderId",
                        columns: x => new { x.TenantID, x.OrderId },
                        principalTable: "SalesOrders",
                        principalColumns: new[] { "TenantID", "Id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SalesOrderLines",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantID = table.Column<Guid>(type: "uuid", nullable: false),
                    OrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    VariantId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProductName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Sku = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Quantity = table.Column<int>(type: "integer", nullable: false),
                    UnitPrice = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    LineDiscount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    TaxRateId = table.Column<Guid>(type: "uuid", nullable: true),
                    TaxRatePercent = table.Column<decimal>(type: "numeric(7,4)", precision: 7, scale: 4, nullable: false),
                    TaxAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    LineTotal = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SalesOrderLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SalesOrderLines_ProductVariants_TenantID_VariantId",
                        columns: x => new { x.TenantID, x.VariantId },
                        principalTable: "ProductVariants",
                        principalColumns: new[] { "TenantID", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SalesOrderLines_SalesOrders_TenantID_OrderId",
                        columns: x => new { x.TenantID, x.OrderId },
                        principalTable: "SalesOrders",
                        principalColumns: new[] { "TenantID", "Id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SalesOrderLines_TaxRates_TenantID_TaxRateId",
                        columns: x => new { x.TenantID, x.TaxRateId },
                        principalTable: "TaxRates",
                        principalColumns: new[] { "TenantID", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Payments_TenantID_OrderId",
                table: "Payments",
                columns: new[] { "TenantID", "OrderId" });

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrderLines_TenantID_OrderId",
                table: "SalesOrderLines",
                columns: new[] { "TenantID", "OrderId" });

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrderLines_TenantID_TaxRateId",
                table: "SalesOrderLines",
                columns: new[] { "TenantID", "TaxRateId" });

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrderLines_TenantID_VariantId",
                table: "SalesOrderLines",
                columns: new[] { "TenantID", "VariantId" });

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrders_TenantID_CashierUserId",
                table: "SalesOrders",
                columns: new[] { "TenantID", "CashierUserId" });

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrders_TenantID_CustomerId",
                table: "SalesOrders",
                columns: new[] { "TenantID", "CustomerId" });

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrders_TenantID_StoreId",
                table: "SalesOrders",
                columns: new[] { "TenantID", "StoreId" });

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrders_TenantID_TransactionDateTime",
                table: "SalesOrders",
                columns: new[] { "TenantID", "TransactionDateTime" });

            migrationBuilder.CreateIndex(
                name: "IX_TaxRates_TenantID_Name",
                table: "TaxRates",
                columns: new[] { "TenantID", "Name" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Payments");

            migrationBuilder.DropTable(
                name: "SalesOrderLines");

            migrationBuilder.DropTable(
                name: "SalesOrders");

            migrationBuilder.DropTable(
                name: "TaxRates");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_Users_TenantID_Id",
                table: "Users");
        }
    }
}
