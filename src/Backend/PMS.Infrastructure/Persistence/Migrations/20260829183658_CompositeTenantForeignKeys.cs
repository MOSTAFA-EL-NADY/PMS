using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PMS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CompositeTenantForeignKeys : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Attributes_Categories_CategoryId",
                table: "Attributes");

            migrationBuilder.DropForeignKey(
                name: "FK_AttributeValues_Attributes_AttributeId",
                table: "AttributeValues");

            migrationBuilder.DropForeignKey(
                name: "FK_Categories_Categories_ParentCategoryId",
                table: "Categories");

            migrationBuilder.DropForeignKey(
                name: "FK_InventoryStock_ProductVariants_VariantId",
                table: "InventoryStock");

            migrationBuilder.DropForeignKey(
                name: "FK_InventoryStock_Stores_StoreId",
                table: "InventoryStock");

            migrationBuilder.DropForeignKey(
                name: "FK_ProductMedia_ProductVariants_VariantId",
                table: "ProductMedia");

            migrationBuilder.DropForeignKey(
                name: "FK_ProductMedia_Products_ProductId",
                table: "ProductMedia");

            migrationBuilder.DropForeignKey(
                name: "FK_Products_Categories_CategoryId",
                table: "Products");

            migrationBuilder.DropForeignKey(
                name: "FK_ProductVariants_Products_ProductId",
                table: "ProductVariants");

            migrationBuilder.DropForeignKey(
                name: "FK_StockTransferLines_ProductVariants_VariantId",
                table: "StockTransferLines");

            migrationBuilder.DropForeignKey(
                name: "FK_StockTransferLines_StockTransfers_TransferId",
                table: "StockTransferLines");

            migrationBuilder.DropForeignKey(
                name: "FK_StockTransfers_Stores_DestinationStoreId",
                table: "StockTransfers");

            migrationBuilder.DropForeignKey(
                name: "FK_StockTransfers_Stores_SourceStoreId",
                table: "StockTransfers");

            migrationBuilder.DropForeignKey(
                name: "FK_Users_Roles_RoleId",
                table: "Users");

            migrationBuilder.DropForeignKey(
                name: "FK_Users_Stores_StoreId",
                table: "Users");

            migrationBuilder.DropForeignKey(
                name: "FK_VariantAttributeMap_AttributeValues_ValueId",
                table: "VariantAttributeMap");

            migrationBuilder.DropForeignKey(
                name: "FK_VariantAttributeMap_ProductVariants_VariantId",
                table: "VariantAttributeMap");

            migrationBuilder.DropIndex(
                name: "IX_VariantAttributeMap_ValueId",
                table: "VariantAttributeMap");

            migrationBuilder.DropIndex(
                name: "IX_Users_RoleId",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "IX_Users_StoreId",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "IX_StockTransfers_DestinationStoreId",
                table: "StockTransfers");

            migrationBuilder.DropIndex(
                name: "IX_StockTransfers_SourceStoreId",
                table: "StockTransfers");

            migrationBuilder.DropIndex(
                name: "IX_StockTransferLines_TransferId",
                table: "StockTransferLines");

            migrationBuilder.DropIndex(
                name: "IX_StockTransferLines_VariantId",
                table: "StockTransferLines");

            migrationBuilder.DropIndex(
                name: "IX_ProductVariants_ProductId",
                table: "ProductVariants");

            migrationBuilder.DropIndex(
                name: "IX_Products_CategoryId",
                table: "Products");

            migrationBuilder.DropIndex(
                name: "IX_ProductMedia_ProductId",
                table: "ProductMedia");

            migrationBuilder.DropIndex(
                name: "IX_ProductMedia_VariantId",
                table: "ProductMedia");

            migrationBuilder.DropIndex(
                name: "IX_InventoryStock_StoreId",
                table: "InventoryStock");

            migrationBuilder.DropIndex(
                name: "IX_InventoryStock_VariantId",
                table: "InventoryStock");

            migrationBuilder.DropIndex(
                name: "IX_Categories_ParentCategoryId",
                table: "Categories");

            migrationBuilder.DropIndex(
                name: "IX_AttributeValues_AttributeId",
                table: "AttributeValues");

            migrationBuilder.DropIndex(
                name: "IX_Attributes_CategoryId",
                table: "Attributes");

            migrationBuilder.AddUniqueConstraint(
                name: "AK_Stores_TenantID_Id",
                table: "Stores",
                columns: new[] { "TenantID", "Id" });

            migrationBuilder.AddUniqueConstraint(
                name: "AK_StockTransfers_TenantID_Id",
                table: "StockTransfers",
                columns: new[] { "TenantID", "Id" });

            migrationBuilder.AddUniqueConstraint(
                name: "AK_Roles_TenantID_Id",
                table: "Roles",
                columns: new[] { "TenantID", "Id" });

            migrationBuilder.AddUniqueConstraint(
                name: "AK_ProductVariants_TenantID_Id",
                table: "ProductVariants",
                columns: new[] { "TenantID", "Id" });

            migrationBuilder.AddUniqueConstraint(
                name: "AK_Products_TenantID_Id",
                table: "Products",
                columns: new[] { "TenantID", "Id" });

            migrationBuilder.AddUniqueConstraint(
                name: "AK_Categories_TenantID_Id",
                table: "Categories",
                columns: new[] { "TenantID", "Id" });

            migrationBuilder.AddUniqueConstraint(
                name: "AK_AttributeValues_TenantID_Id",
                table: "AttributeValues",
                columns: new[] { "TenantID", "Id" });

            migrationBuilder.AddUniqueConstraint(
                name: "AK_Attributes_TenantID_Id",
                table: "Attributes",
                columns: new[] { "TenantID", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_VariantAttributeMap_TenantID_ValueId",
                table: "VariantAttributeMap",
                columns: new[] { "TenantID", "ValueId" });

            migrationBuilder.CreateIndex(
                name: "IX_VariantAttributeMap_TenantID_VariantId",
                table: "VariantAttributeMap",
                columns: new[] { "TenantID", "VariantId" });

            migrationBuilder.CreateIndex(
                name: "IX_Users_TenantID_RoleId",
                table: "Users",
                columns: new[] { "TenantID", "RoleId" });

            migrationBuilder.CreateIndex(
                name: "IX_Users_TenantID_StoreId",
                table: "Users",
                columns: new[] { "TenantID", "StoreId" });

            migrationBuilder.CreateIndex(
                name: "IX_StockTransfers_TenantID_DestinationStoreId",
                table: "StockTransfers",
                columns: new[] { "TenantID", "DestinationStoreId" });

            migrationBuilder.CreateIndex(
                name: "IX_StockTransfers_TenantID_SourceStoreId",
                table: "StockTransfers",
                columns: new[] { "TenantID", "SourceStoreId" });

            migrationBuilder.CreateIndex(
                name: "IX_StockTransferLines_TenantID_TransferId",
                table: "StockTransferLines",
                columns: new[] { "TenantID", "TransferId" });

            migrationBuilder.CreateIndex(
                name: "IX_StockTransferLines_TenantID_VariantId",
                table: "StockTransferLines",
                columns: new[] { "TenantID", "VariantId" });

            migrationBuilder.CreateIndex(
                name: "IX_ProductVariants_TenantID_ProductId",
                table: "ProductVariants",
                columns: new[] { "TenantID", "ProductId" });

            migrationBuilder.CreateIndex(
                name: "IX_ProductMedia_TenantID_ProductId",
                table: "ProductMedia",
                columns: new[] { "TenantID", "ProductId" });

            migrationBuilder.CreateIndex(
                name: "IX_ProductMedia_TenantID_VariantId",
                table: "ProductMedia",
                columns: new[] { "TenantID", "VariantId" });

            migrationBuilder.CreateIndex(
                name: "IX_InventoryStock_TenantID_StoreId",
                table: "InventoryStock",
                columns: new[] { "TenantID", "StoreId" });

            migrationBuilder.CreateIndex(
                name: "IX_Categories_TenantID_ParentCategoryId",
                table: "Categories",
                columns: new[] { "TenantID", "ParentCategoryId" });

            migrationBuilder.AddForeignKey(
                name: "FK_Attributes_Categories_TenantID_CategoryId",
                table: "Attributes",
                columns: new[] { "TenantID", "CategoryId" },
                principalTable: "Categories",
                principalColumns: new[] { "TenantID", "Id" },
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_AttributeValues_Attributes_TenantID_AttributeId",
                table: "AttributeValues",
                columns: new[] { "TenantID", "AttributeId" },
                principalTable: "Attributes",
                principalColumns: new[] { "TenantID", "Id" },
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Categories_Categories_TenantID_ParentCategoryId",
                table: "Categories",
                columns: new[] { "TenantID", "ParentCategoryId" },
                principalTable: "Categories",
                principalColumns: new[] { "TenantID", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_InventoryStock_ProductVariants_TenantID_VariantId",
                table: "InventoryStock",
                columns: new[] { "TenantID", "VariantId" },
                principalTable: "ProductVariants",
                principalColumns: new[] { "TenantID", "Id" },
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_InventoryStock_Stores_TenantID_StoreId",
                table: "InventoryStock",
                columns: new[] { "TenantID", "StoreId" },
                principalTable: "Stores",
                principalColumns: new[] { "TenantID", "Id" },
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ProductMedia_ProductVariants_TenantID_VariantId",
                table: "ProductMedia",
                columns: new[] { "TenantID", "VariantId" },
                principalTable: "ProductVariants",
                principalColumns: new[] { "TenantID", "Id" },
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ProductMedia_Products_TenantID_ProductId",
                table: "ProductMedia",
                columns: new[] { "TenantID", "ProductId" },
                principalTable: "Products",
                principalColumns: new[] { "TenantID", "Id" },
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Products_Categories_TenantID_CategoryId",
                table: "Products",
                columns: new[] { "TenantID", "CategoryId" },
                principalTable: "Categories",
                principalColumns: new[] { "TenantID", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ProductVariants_Products_TenantID_ProductId",
                table: "ProductVariants",
                columns: new[] { "TenantID", "ProductId" },
                principalTable: "Products",
                principalColumns: new[] { "TenantID", "Id" },
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_StockTransferLines_ProductVariants_TenantID_VariantId",
                table: "StockTransferLines",
                columns: new[] { "TenantID", "VariantId" },
                principalTable: "ProductVariants",
                principalColumns: new[] { "TenantID", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StockTransferLines_StockTransfers_TenantID_TransferId",
                table: "StockTransferLines",
                columns: new[] { "TenantID", "TransferId" },
                principalTable: "StockTransfers",
                principalColumns: new[] { "TenantID", "Id" },
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_StockTransfers_Stores_TenantID_DestinationStoreId",
                table: "StockTransfers",
                columns: new[] { "TenantID", "DestinationStoreId" },
                principalTable: "Stores",
                principalColumns: new[] { "TenantID", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StockTransfers_Stores_TenantID_SourceStoreId",
                table: "StockTransfers",
                columns: new[] { "TenantID", "SourceStoreId" },
                principalTable: "Stores",
                principalColumns: new[] { "TenantID", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Users_Roles_TenantID_RoleId",
                table: "Users",
                columns: new[] { "TenantID", "RoleId" },
                principalTable: "Roles",
                principalColumns: new[] { "TenantID", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Users_Stores_TenantID_StoreId",
                table: "Users",
                columns: new[] { "TenantID", "StoreId" },
                principalTable: "Stores",
                principalColumns: new[] { "TenantID", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_VariantAttributeMap_AttributeValues_TenantID_ValueId",
                table: "VariantAttributeMap",
                columns: new[] { "TenantID", "ValueId" },
                principalTable: "AttributeValues",
                principalColumns: new[] { "TenantID", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_VariantAttributeMap_ProductVariants_TenantID_VariantId",
                table: "VariantAttributeMap",
                columns: new[] { "TenantID", "VariantId" },
                principalTable: "ProductVariants",
                principalColumns: new[] { "TenantID", "Id" },
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Attributes_Categories_TenantID_CategoryId",
                table: "Attributes");

            migrationBuilder.DropForeignKey(
                name: "FK_AttributeValues_Attributes_TenantID_AttributeId",
                table: "AttributeValues");

            migrationBuilder.DropForeignKey(
                name: "FK_Categories_Categories_TenantID_ParentCategoryId",
                table: "Categories");

            migrationBuilder.DropForeignKey(
                name: "FK_InventoryStock_ProductVariants_TenantID_VariantId",
                table: "InventoryStock");

            migrationBuilder.DropForeignKey(
                name: "FK_InventoryStock_Stores_TenantID_StoreId",
                table: "InventoryStock");

            migrationBuilder.DropForeignKey(
                name: "FK_ProductMedia_ProductVariants_TenantID_VariantId",
                table: "ProductMedia");

            migrationBuilder.DropForeignKey(
                name: "FK_ProductMedia_Products_TenantID_ProductId",
                table: "ProductMedia");

            migrationBuilder.DropForeignKey(
                name: "FK_Products_Categories_TenantID_CategoryId",
                table: "Products");

            migrationBuilder.DropForeignKey(
                name: "FK_ProductVariants_Products_TenantID_ProductId",
                table: "ProductVariants");

            migrationBuilder.DropForeignKey(
                name: "FK_StockTransferLines_ProductVariants_TenantID_VariantId",
                table: "StockTransferLines");

            migrationBuilder.DropForeignKey(
                name: "FK_StockTransferLines_StockTransfers_TenantID_TransferId",
                table: "StockTransferLines");

            migrationBuilder.DropForeignKey(
                name: "FK_StockTransfers_Stores_TenantID_DestinationStoreId",
                table: "StockTransfers");

            migrationBuilder.DropForeignKey(
                name: "FK_StockTransfers_Stores_TenantID_SourceStoreId",
                table: "StockTransfers");

            migrationBuilder.DropForeignKey(
                name: "FK_Users_Roles_TenantID_RoleId",
                table: "Users");

            migrationBuilder.DropForeignKey(
                name: "FK_Users_Stores_TenantID_StoreId",
                table: "Users");

            migrationBuilder.DropForeignKey(
                name: "FK_VariantAttributeMap_AttributeValues_TenantID_ValueId",
                table: "VariantAttributeMap");

            migrationBuilder.DropForeignKey(
                name: "FK_VariantAttributeMap_ProductVariants_TenantID_VariantId",
                table: "VariantAttributeMap");

            migrationBuilder.DropIndex(
                name: "IX_VariantAttributeMap_TenantID_ValueId",
                table: "VariantAttributeMap");

            migrationBuilder.DropIndex(
                name: "IX_VariantAttributeMap_TenantID_VariantId",
                table: "VariantAttributeMap");

            migrationBuilder.DropIndex(
                name: "IX_Users_TenantID_RoleId",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "IX_Users_TenantID_StoreId",
                table: "Users");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_Stores_TenantID_Id",
                table: "Stores");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_StockTransfers_TenantID_Id",
                table: "StockTransfers");

            migrationBuilder.DropIndex(
                name: "IX_StockTransfers_TenantID_DestinationStoreId",
                table: "StockTransfers");

            migrationBuilder.DropIndex(
                name: "IX_StockTransfers_TenantID_SourceStoreId",
                table: "StockTransfers");

            migrationBuilder.DropIndex(
                name: "IX_StockTransferLines_TenantID_TransferId",
                table: "StockTransferLines");

            migrationBuilder.DropIndex(
                name: "IX_StockTransferLines_TenantID_VariantId",
                table: "StockTransferLines");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_Roles_TenantID_Id",
                table: "Roles");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_ProductVariants_TenantID_Id",
                table: "ProductVariants");

            migrationBuilder.DropIndex(
                name: "IX_ProductVariants_TenantID_ProductId",
                table: "ProductVariants");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_Products_TenantID_Id",
                table: "Products");

            migrationBuilder.DropIndex(
                name: "IX_ProductMedia_TenantID_ProductId",
                table: "ProductMedia");

            migrationBuilder.DropIndex(
                name: "IX_ProductMedia_TenantID_VariantId",
                table: "ProductMedia");

            migrationBuilder.DropIndex(
                name: "IX_InventoryStock_TenantID_StoreId",
                table: "InventoryStock");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_Categories_TenantID_Id",
                table: "Categories");

            migrationBuilder.DropIndex(
                name: "IX_Categories_TenantID_ParentCategoryId",
                table: "Categories");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_AttributeValues_TenantID_Id",
                table: "AttributeValues");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_Attributes_TenantID_Id",
                table: "Attributes");

            migrationBuilder.CreateIndex(
                name: "IX_VariantAttributeMap_ValueId",
                table: "VariantAttributeMap",
                column: "ValueId");

            migrationBuilder.CreateIndex(
                name: "IX_Users_RoleId",
                table: "Users",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "IX_Users_StoreId",
                table: "Users",
                column: "StoreId");

            migrationBuilder.CreateIndex(
                name: "IX_StockTransfers_DestinationStoreId",
                table: "StockTransfers",
                column: "DestinationStoreId");

            migrationBuilder.CreateIndex(
                name: "IX_StockTransfers_SourceStoreId",
                table: "StockTransfers",
                column: "SourceStoreId");

            migrationBuilder.CreateIndex(
                name: "IX_StockTransferLines_TransferId",
                table: "StockTransferLines",
                column: "TransferId");

            migrationBuilder.CreateIndex(
                name: "IX_StockTransferLines_VariantId",
                table: "StockTransferLines",
                column: "VariantId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductVariants_ProductId",
                table: "ProductVariants",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_Products_CategoryId",
                table: "Products",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductMedia_ProductId",
                table: "ProductMedia",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductMedia_VariantId",
                table: "ProductMedia",
                column: "VariantId");

            migrationBuilder.CreateIndex(
                name: "IX_InventoryStock_StoreId",
                table: "InventoryStock",
                column: "StoreId");

            migrationBuilder.CreateIndex(
                name: "IX_InventoryStock_VariantId",
                table: "InventoryStock",
                column: "VariantId");

            migrationBuilder.CreateIndex(
                name: "IX_Categories_ParentCategoryId",
                table: "Categories",
                column: "ParentCategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_AttributeValues_AttributeId",
                table: "AttributeValues",
                column: "AttributeId");

            migrationBuilder.CreateIndex(
                name: "IX_Attributes_CategoryId",
                table: "Attributes",
                column: "CategoryId");

            migrationBuilder.AddForeignKey(
                name: "FK_Attributes_Categories_CategoryId",
                table: "Attributes",
                column: "CategoryId",
                principalTable: "Categories",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_AttributeValues_Attributes_AttributeId",
                table: "AttributeValues",
                column: "AttributeId",
                principalTable: "Attributes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Categories_Categories_ParentCategoryId",
                table: "Categories",
                column: "ParentCategoryId",
                principalTable: "Categories",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_InventoryStock_ProductVariants_VariantId",
                table: "InventoryStock",
                column: "VariantId",
                principalTable: "ProductVariants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_InventoryStock_Stores_StoreId",
                table: "InventoryStock",
                column: "StoreId",
                principalTable: "Stores",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ProductMedia_ProductVariants_VariantId",
                table: "ProductMedia",
                column: "VariantId",
                principalTable: "ProductVariants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ProductMedia_Products_ProductId",
                table: "ProductMedia",
                column: "ProductId",
                principalTable: "Products",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Products_Categories_CategoryId",
                table: "Products",
                column: "CategoryId",
                principalTable: "Categories",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ProductVariants_Products_ProductId",
                table: "ProductVariants",
                column: "ProductId",
                principalTable: "Products",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_StockTransferLines_ProductVariants_VariantId",
                table: "StockTransferLines",
                column: "VariantId",
                principalTable: "ProductVariants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StockTransferLines_StockTransfers_TransferId",
                table: "StockTransferLines",
                column: "TransferId",
                principalTable: "StockTransfers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_StockTransfers_Stores_DestinationStoreId",
                table: "StockTransfers",
                column: "DestinationStoreId",
                principalTable: "Stores",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StockTransfers_Stores_SourceStoreId",
                table: "StockTransfers",
                column: "SourceStoreId",
                principalTable: "Stores",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Users_Roles_RoleId",
                table: "Users",
                column: "RoleId",
                principalTable: "Roles",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Users_Stores_StoreId",
                table: "Users",
                column: "StoreId",
                principalTable: "Stores",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_VariantAttributeMap_AttributeValues_ValueId",
                table: "VariantAttributeMap",
                column: "ValueId",
                principalTable: "AttributeValues",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_VariantAttributeMap_ProductVariants_VariantId",
                table: "VariantAttributeMap",
                column: "VariantId",
                principalTable: "ProductVariants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
