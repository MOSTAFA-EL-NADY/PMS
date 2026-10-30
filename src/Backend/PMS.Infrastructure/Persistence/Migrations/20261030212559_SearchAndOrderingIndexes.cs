using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PMS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SearchAndOrderingIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_SalesOrders_TenantID_StoreId",
                table: "SalesOrders");

            migrationBuilder.DropIndex(
                name: "IX_SalesOrders_TenantID_TransactionDateTime",
                table: "SalesOrders");

            migrationBuilder.DropIndex(
                name: "IX_Products_TenantID",
                table: "Products");

            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:btree_gin", ",,")
                .Annotation("Npgsql:PostgresExtension:pg_trgm", ",,");

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrders_TenantID_StoreId_TransactionDateTime",
                table: "SalesOrders",
                columns: new[] { "TenantID", "StoreId", "TransactionDateTime" },
                descending: new[] { false, false, true });

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrders_TenantID_TransactionDateTime",
                table: "SalesOrders",
                columns: new[] { "TenantID", "TransactionDateTime" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_Products_TenantID_Name",
                table: "Products",
                columns: new[] { "TenantID", "Name" });

            // Trigram GIN indexes for substring search (`lower(col) LIKE '%term%'`). Expression
            // indexes can't be modelled in EF, so they live here. TenantID leads (btree_gin) so a
            // search only scans the current tenant's entries.
            migrationBuilder.Sql("""
                CREATE INDEX "IX_Products_TenantID_Name_trgm" ON "Products" USING gin ("TenantID", lower("Name") gin_trgm_ops);
                CREATE INDEX "IX_ProductVariants_TenantID_Sku_trgm" ON "ProductVariants" USING gin ("TenantID", lower("Sku") gin_trgm_ops);
                CREATE INDEX "IX_ProductVariants_TenantID_Barcode_trgm" ON "ProductVariants" USING gin ("TenantID", "Barcode" gin_trgm_ops);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP INDEX "IX_Products_TenantID_Name_trgm";
                DROP INDEX "IX_ProductVariants_TenantID_Sku_trgm";
                DROP INDEX "IX_ProductVariants_TenantID_Barcode_trgm";
                """);
            migrationBuilder.DropIndex(
                name: "IX_SalesOrders_TenantID_StoreId_TransactionDateTime",
                table: "SalesOrders");

            migrationBuilder.DropIndex(
                name: "IX_SalesOrders_TenantID_TransactionDateTime",
                table: "SalesOrders");

            migrationBuilder.DropIndex(
                name: "IX_Products_TenantID_Name",
                table: "Products");

            migrationBuilder.AlterDatabase()
                .OldAnnotation("Npgsql:PostgresExtension:btree_gin", ",,")
                .OldAnnotation("Npgsql:PostgresExtension:pg_trgm", ",,");

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrders_TenantID_StoreId",
                table: "SalesOrders",
                columns: new[] { "TenantID", "StoreId" });

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrders_TenantID_TransactionDateTime",
                table: "SalesOrders",
                columns: new[] { "TenantID", "TransactionDateTime" });

            migrationBuilder.CreateIndex(
                name: "IX_Products_TenantID",
                table: "Products",
                column: "TenantID");
        }
    }
}
