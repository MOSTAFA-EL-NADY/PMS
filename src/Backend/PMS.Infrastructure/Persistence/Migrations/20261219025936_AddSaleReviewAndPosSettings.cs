using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PMS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSaleReviewAndPosSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "NeedsReview",
                table: "SalesOrders",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<List<string>>(
                name: "ReviewReasons",
                table: "SalesOrders",
                type: "text[]",
                nullable: false,
                defaultValueSql: "'{}'::text[]");

            migrationBuilder.AddColumn<DateTime>(
                name: "ReviewedAt",
                table: "SalesOrders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ReviewedByUserId",
                table: "SalesOrders",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "PosSettings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantID = table.Column<Guid>(type: "uuid", nullable: false),
                    MaxManualDiscountPercent = table.Column<decimal>(type: "numeric(7,4)", precision: 7, scale: 4, nullable: false, defaultValue: 10m),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PosSettings", x => x.Id);
                    table.CheckConstraint("CK_PosSettings_MaxManualDiscount", "\"MaxManualDiscountPercent\" > 0 AND \"MaxManualDiscountPercent\" < 100");
                    table.ForeignKey(
                        name: "FK_PosSettings_Tenants_TenantID",
                        column: x => x.TenantID,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrders_TenantID_ReviewedByUserId",
                table: "SalesOrders",
                columns: new[] { "TenantID", "ReviewedByUserId" });

            migrationBuilder.CreateIndex(
                name: "IX_PosSettings_TenantID",
                table: "PosSettings",
                column: "TenantID",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_SalesOrders_Users_TenantID_ReviewedByUserId",
                table: "SalesOrders",
                columns: new[] { "TenantID", "ReviewedByUserId" },
                principalTable: "Users",
                principalColumns: new[] { "TenantID", "Id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_SalesOrders_Users_TenantID_ReviewedByUserId",
                table: "SalesOrders");

            migrationBuilder.DropTable(
                name: "PosSettings");

            migrationBuilder.DropIndex(
                name: "IX_SalesOrders_TenantID_ReviewedByUserId",
                table: "SalesOrders");

            migrationBuilder.DropColumn(
                name: "NeedsReview",
                table: "SalesOrders");

            migrationBuilder.DropColumn(
                name: "ReviewReasons",
                table: "SalesOrders");

            migrationBuilder.DropColumn(
                name: "ReviewedAt",
                table: "SalesOrders");

            migrationBuilder.DropColumn(
                name: "ReviewedByUserId",
                table: "SalesOrders");
        }
    }
}
