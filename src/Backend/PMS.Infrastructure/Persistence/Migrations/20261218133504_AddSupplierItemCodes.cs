using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PMS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSupplierItemCodes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SupplierItemCodes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantID = table.Column<Guid>(type: "uuid", nullable: false),
                    SupplierId = table.Column<Guid>(type: "uuid", nullable: false),
                    VariantId = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupplierItemCodes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SupplierItemCodes_ProductVariants_TenantID_VariantId",
                        columns: x => new { x.TenantID, x.VariantId },
                        principalTable: "ProductVariants",
                        principalColumns: new[] { "TenantID", "Id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SupplierItemCodes_Suppliers_TenantID_SupplierId",
                        columns: x => new { x.TenantID, x.SupplierId },
                        principalTable: "Suppliers",
                        principalColumns: new[] { "TenantID", "Id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SupplierItemCodes_TenantID_SupplierId",
                table: "SupplierItemCodes",
                columns: new[] { "TenantID", "SupplierId" });

            migrationBuilder.CreateIndex(
                name: "IX_SupplierItemCodes_TenantID_VariantId",
                table: "SupplierItemCodes",
                columns: new[] { "TenantID", "VariantId" });

            // One item per code per supplier, case ignored (EF can't model an expression index).
            migrationBuilder.Sql(
                "CREATE UNIQUE INDEX \"IX_SupplierItemCodes_TenantID_SupplierId_LowerCode\" ON \"SupplierItemCodes\" (\"TenantID\", \"SupplierId\", lower(\"Code\"));");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SupplierItemCodes");
        }
    }
}
