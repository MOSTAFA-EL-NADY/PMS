using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PMS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPricingAndPromotions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Promotions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantID = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Type = table.Column<int>(type: "integer", nullable: false),
                    Value = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    BuyQuantity = table.Column<int>(type: "integer", nullable: false),
                    GetQuantity = table.Column<int>(type: "integer", nullable: false),
                    Scope = table.Column<int>(type: "integer", nullable: false),
                    StartsAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    EndsAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Promotions", x => x.Id);
                    table.UniqueConstraint("AK_Promotions_TenantID_Id", x => new { x.TenantID, x.Id });
                    table.CheckConstraint("CK_Promotions_Period", "\"EndsAt\" IS NULL OR \"EndsAt\" > \"StartsAt\"");
                    table.CheckConstraint("CK_Promotions_Value", "\"Value\" >= 0");
                });

            migrationBuilder.CreateTable(
                name: "PromotionTargets",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantID = table.Column<Guid>(type: "uuid", nullable: false),
                    PromotionId = table.Column<Guid>(type: "uuid", nullable: false),
                    CategoryId = table.Column<Guid>(type: "uuid", nullable: true),
                    ProductId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PromotionTargets", x => x.Id);
                    table.CheckConstraint("CK_PromotionTargets_OneTarget", "(\"CategoryId\" IS NOT NULL) <> (\"ProductId\" IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_PromotionTargets_Categories_TenantID_CategoryId",
                        columns: x => new { x.TenantID, x.CategoryId },
                        principalTable: "Categories",
                        principalColumns: new[] { "TenantID", "Id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PromotionTargets_Products_TenantID_ProductId",
                        columns: x => new { x.TenantID, x.ProductId },
                        principalTable: "Products",
                        principalColumns: new[] { "TenantID", "Id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PromotionTargets_Promotions_TenantID_PromotionId",
                        columns: x => new { x.TenantID, x.PromotionId },
                        principalTable: "Promotions",
                        principalColumns: new[] { "TenantID", "Id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SalesOrderDiscounts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantID = table.Column<Guid>(type: "uuid", nullable: false),
                    OrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    LineId = table.Column<Guid>(type: "uuid", nullable: true),
                    Source = table.Column<int>(type: "integer", nullable: false),
                    PromotionId = table.Column<Guid>(type: "uuid", nullable: true),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Kind = table.Column<int>(type: "integer", nullable: true),
                    Value = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Reason = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SalesOrderDiscounts", x => x.Id);
                    table.CheckConstraint("CK_SalesOrderDiscounts_Amount", "\"Amount\" >= 0");
                    table.ForeignKey(
                        name: "FK_SalesOrderDiscounts_Promotions_TenantID_PromotionId",
                        columns: x => new { x.TenantID, x.PromotionId },
                        principalTable: "Promotions",
                        principalColumns: new[] { "TenantID", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SalesOrderDiscounts_SalesOrderLines_TenantID_LineId",
                        columns: x => new { x.TenantID, x.LineId },
                        principalTable: "SalesOrderLines",
                        principalColumns: new[] { "TenantID", "Id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SalesOrderDiscounts_SalesOrders_TenantID_OrderId",
                        columns: x => new { x.TenantID, x.OrderId },
                        principalTable: "SalesOrders",
                        principalColumns: new[] { "TenantID", "Id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Promotions_TenantID_IsActive_EndsAt",
                table: "Promotions",
                columns: new[] { "TenantID", "IsActive", "EndsAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Promotions_TenantID_StartsAt",
                table: "Promotions",
                columns: new[] { "TenantID", "StartsAt" });

            migrationBuilder.CreateIndex(
                name: "IX_PromotionTargets_TenantID_CategoryId",
                table: "PromotionTargets",
                columns: new[] { "TenantID", "CategoryId" });

            migrationBuilder.CreateIndex(
                name: "IX_PromotionTargets_TenantID_ProductId",
                table: "PromotionTargets",
                columns: new[] { "TenantID", "ProductId" });

            migrationBuilder.CreateIndex(
                name: "IX_PromotionTargets_TenantID_PromotionId",
                table: "PromotionTargets",
                columns: new[] { "TenantID", "PromotionId" });

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrderDiscounts_TenantID_LineId",
                table: "SalesOrderDiscounts",
                columns: new[] { "TenantID", "LineId" });

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrderDiscounts_TenantID_OrderId",
                table: "SalesOrderDiscounts",
                columns: new[] { "TenantID", "OrderId" });

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrderDiscounts_TenantID_PromotionId",
                table: "SalesOrderDiscounts",
                columns: new[] { "TenantID", "PromotionId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PromotionTargets");

            migrationBuilder.DropTable(
                name: "SalesOrderDiscounts");

            migrationBuilder.DropTable(
                name: "Promotions");
        }
    }
}
