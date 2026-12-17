using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PMS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSupplierInvoiceNumber : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "SupplierInvoiceNumber",
                table: "PurchaseOrders",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOrders_TenantID_SupplierId_SupplierInvoiceNumber",
                table: "PurchaseOrders",
                columns: new[] { "TenantID", "SupplierId", "SupplierInvoiceNumber" },
                unique: true,
                filter: "\"SupplierInvoiceNumber\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PurchaseOrders_TenantID_SupplierId_SupplierInvoiceNumber",
                table: "PurchaseOrders");

            migrationBuilder.DropColumn(
                name: "SupplierInvoiceNumber",
                table: "PurchaseOrders");
        }
    }
}
