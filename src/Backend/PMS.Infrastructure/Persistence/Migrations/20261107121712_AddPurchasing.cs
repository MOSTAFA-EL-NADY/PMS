using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PMS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPurchasing : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "LastPurchaseOrderNumber",
                table: "Tenants",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.CreateTable(
                name: "Suppliers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantID = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ContactName = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    Email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    Phone = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    Address = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Suppliers", x => x.Id);
                    table.UniqueConstraint("AK_Suppliers_TenantID_Id", x => new { x.TenantID, x.Id });
                    table.ForeignKey(
                        name: "FK_Suppliers_Tenants_TenantID",
                        column: x => x.TenantID,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PurchaseOrders",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantID = table.Column<Guid>(type: "uuid", nullable: false),
                    PoNumber = table.Column<long>(type: "bigint", nullable: false),
                    SupplierId = table.Column<Guid>(type: "uuid", nullable: false),
                    StoreId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    OrderedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ExpectedDate = table.Column<DateOnly>(type: "date", nullable: true),
                    Notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    OrderedTotal = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    ReceivedTotal = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    ClosedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CloseReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PurchaseOrders", x => x.Id);
                    table.UniqueConstraint("AK_PurchaseOrders_TenantID_Id", x => new { x.TenantID, x.Id });
                    table.CheckConstraint("CK_PurchaseOrders_OrderedTotal", "\"OrderedTotal\" >= 0");
                    table.CheckConstraint("CK_PurchaseOrders_ReceivedTotal", "\"ReceivedTotal\" >= 0");
                    table.ForeignKey(
                        name: "FK_PurchaseOrders_Stores_TenantID_StoreId",
                        columns: x => new { x.TenantID, x.StoreId },
                        principalTable: "Stores",
                        principalColumns: new[] { "TenantID", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseOrders_Suppliers_TenantID_SupplierId",
                        columns: x => new { x.TenantID, x.SupplierId },
                        principalTable: "Suppliers",
                        principalColumns: new[] { "TenantID", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseOrders_Users_TenantID_CreatedByUserId",
                        columns: x => new { x.TenantID, x.CreatedByUserId },
                        principalTable: "Users",
                        principalColumns: new[] { "TenantID", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "GoodsReceipts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantID = table.Column<Guid>(type: "uuid", nullable: false),
                    PurchaseOrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    StoreId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    ReceivedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Total = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GoodsReceipts", x => x.Id);
                    table.UniqueConstraint("AK_GoodsReceipts_TenantID_Id", x => new { x.TenantID, x.Id });
                    table.CheckConstraint("CK_GoodsReceipts_Total", "\"Total\" >= 0");
                    table.ForeignKey(
                        name: "FK_GoodsReceipts_PurchaseOrders_TenantID_PurchaseOrderId",
                        columns: x => new { x.TenantID, x.PurchaseOrderId },
                        principalTable: "PurchaseOrders",
                        principalColumns: new[] { "TenantID", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GoodsReceipts_Stores_TenantID_StoreId",
                        columns: x => new { x.TenantID, x.StoreId },
                        principalTable: "Stores",
                        principalColumns: new[] { "TenantID", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GoodsReceipts_Users_TenantID_UserId",
                        columns: x => new { x.TenantID, x.UserId },
                        principalTable: "Users",
                        principalColumns: new[] { "TenantID", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PurchaseOrderLines",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantID = table.Column<Guid>(type: "uuid", nullable: false),
                    PurchaseOrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    VariantId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProductName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Sku = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    QuantityOrdered = table.Column<int>(type: "integer", nullable: false),
                    QuantityReceived = table.Column<int>(type: "integer", nullable: false),
                    UnitCost = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PurchaseOrderLines", x => x.Id);
                    table.UniqueConstraint("AK_PurchaseOrderLines_TenantID_Id", x => new { x.TenantID, x.Id });
                    table.CheckConstraint("CK_PurchaseOrderLines_QuantityOrdered", "\"QuantityOrdered\" > 0");
                    table.CheckConstraint("CK_PurchaseOrderLines_QuantityReceived", "\"QuantityReceived\" >= 0 AND \"QuantityReceived\" <= \"QuantityOrdered\"");
                    table.CheckConstraint("CK_PurchaseOrderLines_UnitCost", "\"UnitCost\" >= 0");
                    table.ForeignKey(
                        name: "FK_PurchaseOrderLines_ProductVariants_TenantID_VariantId",
                        columns: x => new { x.TenantID, x.VariantId },
                        principalTable: "ProductVariants",
                        principalColumns: new[] { "TenantID", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseOrderLines_PurchaseOrders_TenantID_PurchaseOrderId",
                        columns: x => new { x.TenantID, x.PurchaseOrderId },
                        principalTable: "PurchaseOrders",
                        principalColumns: new[] { "TenantID", "Id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "GoodsReceiptLines",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantID = table.Column<Guid>(type: "uuid", nullable: false),
                    GoodsReceiptId = table.Column<Guid>(type: "uuid", nullable: false),
                    PurchaseOrderLineId = table.Column<Guid>(type: "uuid", nullable: false),
                    VariantId = table.Column<Guid>(type: "uuid", nullable: false),
                    Quantity = table.Column<int>(type: "integer", nullable: false),
                    UnitCost = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    LineTotal = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GoodsReceiptLines", x => x.Id);
                    table.CheckConstraint("CK_GoodsReceiptLines_LineTotal", "\"LineTotal\" >= 0");
                    table.CheckConstraint("CK_GoodsReceiptLines_Quantity", "\"Quantity\" > 0");
                    table.CheckConstraint("CK_GoodsReceiptLines_UnitCost", "\"UnitCost\" >= 0");
                    table.ForeignKey(
                        name: "FK_GoodsReceiptLines_GoodsReceipts_TenantID_GoodsReceiptId",
                        columns: x => new { x.TenantID, x.GoodsReceiptId },
                        principalTable: "GoodsReceipts",
                        principalColumns: new[] { "TenantID", "Id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_GoodsReceiptLines_ProductVariants_TenantID_VariantId",
                        columns: x => new { x.TenantID, x.VariantId },
                        principalTable: "ProductVariants",
                        principalColumns: new[] { "TenantID", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GoodsReceiptLines_PurchaseOrderLines_TenantID_PurchaseOrder~",
                        columns: x => new { x.TenantID, x.PurchaseOrderLineId },
                        principalTable: "PurchaseOrderLines",
                        principalColumns: new[] { "TenantID", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_GoodsReceiptLines_TenantID_GoodsReceiptId",
                table: "GoodsReceiptLines",
                columns: new[] { "TenantID", "GoodsReceiptId" });

            migrationBuilder.CreateIndex(
                name: "IX_GoodsReceiptLines_TenantID_PurchaseOrderLineId",
                table: "GoodsReceiptLines",
                columns: new[] { "TenantID", "PurchaseOrderLineId" });

            migrationBuilder.CreateIndex(
                name: "IX_GoodsReceiptLines_TenantID_VariantId",
                table: "GoodsReceiptLines",
                columns: new[] { "TenantID", "VariantId" });

            migrationBuilder.CreateIndex(
                name: "IX_GoodsReceipts_TenantID_PurchaseOrderId",
                table: "GoodsReceipts",
                columns: new[] { "TenantID", "PurchaseOrderId" });

            migrationBuilder.CreateIndex(
                name: "IX_GoodsReceipts_TenantID_StoreId",
                table: "GoodsReceipts",
                columns: new[] { "TenantID", "StoreId" });

            migrationBuilder.CreateIndex(
                name: "IX_GoodsReceipts_TenantID_UserId",
                table: "GoodsReceipts",
                columns: new[] { "TenantID", "UserId" });

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOrderLines_TenantID_PurchaseOrderId_VariantId",
                table: "PurchaseOrderLines",
                columns: new[] { "TenantID", "PurchaseOrderId", "VariantId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOrderLines_TenantID_VariantId",
                table: "PurchaseOrderLines",
                columns: new[] { "TenantID", "VariantId" });

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOrders_TenantID_CreatedAt",
                table: "PurchaseOrders",
                columns: new[] { "TenantID", "CreatedAt" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOrders_TenantID_CreatedByUserId",
                table: "PurchaseOrders",
                columns: new[] { "TenantID", "CreatedByUserId" });

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOrders_TenantID_PoNumber",
                table: "PurchaseOrders",
                columns: new[] { "TenantID", "PoNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOrders_TenantID_Status_CreatedAt",
                table: "PurchaseOrders",
                columns: new[] { "TenantID", "Status", "CreatedAt" },
                descending: new[] { false, false, true });

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOrders_TenantID_StoreId",
                table: "PurchaseOrders",
                columns: new[] { "TenantID", "StoreId" });

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOrders_TenantID_SupplierId",
                table: "PurchaseOrders",
                columns: new[] { "TenantID", "SupplierId" });

            migrationBuilder.CreateIndex(
                name: "IX_Suppliers_TenantID_Name",
                table: "Suppliers",
                columns: new[] { "TenantID", "Name" });

            // Supplier names are unique per tenant ignoring case. Expression index: EF can't model it,
            // so it lives here only (not in the model snapshot), like the trigram search indexes.
            migrationBuilder.Sql(
                "CREATE UNIQUE INDEX \"IX_Suppliers_TenantID_LowerName\" ON \"Suppliers\" (\"TenantID\", lower(\"Name\"));");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP INDEX IF EXISTS \"IX_Suppliers_TenantID_LowerName\";");

            migrationBuilder.DropTable(
                name: "GoodsReceiptLines");

            migrationBuilder.DropTable(
                name: "GoodsReceipts");

            migrationBuilder.DropTable(
                name: "PurchaseOrderLines");

            migrationBuilder.DropTable(
                name: "PurchaseOrders");

            migrationBuilder.DropTable(
                name: "Suppliers");

            migrationBuilder.DropColumn(
                name: "LastPurchaseOrderNumber",
                table: "Tenants");
        }
    }
}
