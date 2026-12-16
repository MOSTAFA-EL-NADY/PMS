using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PMS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCustomersAndLoyalty : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_SalesOrders_TenantID_CustomerId",
                table: "SalesOrders");

            migrationBuilder.CreateTable(
                name: "Customers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantID = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Phone = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    PhoneDigits = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    Email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    Notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    LoyaltyPoints = table.Column<int>(type: "integer", nullable: false),
                    LifetimePoints = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Customers", x => x.Id);
                    table.UniqueConstraint("AK_Customers_TenantID_Id", x => new { x.TenantID, x.Id });
                    table.ForeignKey(
                        name: "FK_Customers_Tenants_TenantID",
                        column: x => x.TenantID,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "LoyaltySettings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantID = table.Column<Guid>(type: "uuid", nullable: false),
                    IsEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    AmountPerPoint = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    SilverThreshold = table.Column<int>(type: "integer", nullable: false),
                    GoldThreshold = table.Column<int>(type: "integer", nullable: false),
                    PlatinumThreshold = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LoyaltySettings", x => x.Id);
                    table.CheckConstraint("CK_LoyaltySettings_AmountPerPoint", "\"AmountPerPoint\" > 0");
                    table.CheckConstraint("CK_LoyaltySettings_Thresholds", "\"SilverThreshold\" > 0 AND \"SilverThreshold\" < \"GoldThreshold\" AND \"GoldThreshold\" < \"PlatinumThreshold\"");
                    table.ForeignKey(
                        name: "FK_LoyaltySettings_Tenants_TenantID",
                        column: x => x.TenantID,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "LoyaltyTransactions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantID = table.Column<Guid>(type: "uuid", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                    Type = table.Column<int>(type: "integer", nullable: false),
                    Points = table.Column<int>(type: "integer", nullable: false),
                    SalesOrderId = table.Column<Guid>(type: "uuid", nullable: true),
                    SalesReturnId = table.Column<Guid>(type: "uuid", nullable: true),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Note = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LoyaltyTransactions", x => x.Id);
                    table.CheckConstraint("CK_LoyaltyTransactions_Points", "\"Points\" <> 0");
                    table.ForeignKey(
                        name: "FK_LoyaltyTransactions_Customers_TenantID_CustomerId",
                        columns: x => new { x.TenantID, x.CustomerId },
                        principalTable: "Customers",
                        principalColumns: new[] { "TenantID", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LoyaltyTransactions_Returns_TenantID_SalesReturnId",
                        columns: x => new { x.TenantID, x.SalesReturnId },
                        principalTable: "Returns",
                        principalColumns: new[] { "TenantID", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LoyaltyTransactions_SalesOrders_TenantID_SalesOrderId",
                        columns: x => new { x.TenantID, x.SalesOrderId },
                        principalTable: "SalesOrders",
                        principalColumns: new[] { "TenantID", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LoyaltyTransactions_Users_TenantID_UserId",
                        columns: x => new { x.TenantID, x.UserId },
                        principalTable: "Users",
                        principalColumns: new[] { "TenantID", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrders_TenantID_CustomerId_TransactionDateTime",
                table: "SalesOrders",
                columns: new[] { "TenantID", "CustomerId", "TransactionDateTime" },
                descending: new[] { false, false, true });

            migrationBuilder.CreateIndex(
                name: "IX_Customers_TenantID_Name",
                table: "Customers",
                columns: new[] { "TenantID", "Name" });

            migrationBuilder.CreateIndex(
                name: "IX_Customers_TenantID_PhoneDigits",
                table: "Customers",
                columns: new[] { "TenantID", "PhoneDigits" },
                unique: true,
                filter: "\"PhoneDigits\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_LoyaltySettings_TenantID",
                table: "LoyaltySettings",
                column: "TenantID",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LoyaltyTransactions_TenantID_CustomerId_CreatedAt",
                table: "LoyaltyTransactions",
                columns: new[] { "TenantID", "CustomerId", "CreatedAt" },
                descending: new[] { false, false, true });

            migrationBuilder.CreateIndex(
                name: "IX_LoyaltyTransactions_TenantID_SalesOrderId",
                table: "LoyaltyTransactions",
                columns: new[] { "TenantID", "SalesOrderId" });

            migrationBuilder.CreateIndex(
                name: "IX_LoyaltyTransactions_TenantID_SalesReturnId",
                table: "LoyaltyTransactions",
                columns: new[] { "TenantID", "SalesReturnId" });

            migrationBuilder.CreateIndex(
                name: "IX_LoyaltyTransactions_TenantID_UserId",
                table: "LoyaltyTransactions",
                columns: new[] { "TenantID", "UserId" });

            // Before this migration no Customers table existed, so any CustomerId a sale carries
            // points at nothing; clear it so the new FK can be added.
            migrationBuilder.Sql("UPDATE \"SalesOrders\" SET \"CustomerId\" = NULL WHERE \"CustomerId\" IS NOT NULL;");

            // Expression indexes EF can't model (so they are not in the model snapshot):
            // one customer per email per tenant ignoring case, and trigram indexes for substring
            // search — queries use lower(col) LIKE '%term%' (x.ToLower().Contains(term)).
            migrationBuilder.Sql("""
                CREATE UNIQUE INDEX "IX_Customers_TenantID_LowerEmail" ON "Customers" ("TenantID", lower("Email")) WHERE "Email" IS NOT NULL;
                CREATE INDEX "IX_Customers_TenantID_Name_trgm" ON "Customers" USING gin ("TenantID", lower("Name") gin_trgm_ops);
                CREATE INDEX "IX_Customers_TenantID_Email_trgm" ON "Customers" USING gin ("TenantID", lower("Email") gin_trgm_ops);
                CREATE INDEX "IX_Customers_TenantID_PhoneDigits_trgm" ON "Customers" USING gin ("TenantID", "PhoneDigits" gin_trgm_ops);
                """);

            migrationBuilder.AddForeignKey(
                name: "FK_SalesOrders_Customers_TenantID_CustomerId",
                table: "SalesOrders",
                columns: new[] { "TenantID", "CustomerId" },
                principalTable: "Customers",
                principalColumns: new[] { "TenantID", "Id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP INDEX IF EXISTS "IX_Customers_TenantID_LowerEmail";
                DROP INDEX IF EXISTS "IX_Customers_TenantID_Name_trgm";
                DROP INDEX IF EXISTS "IX_Customers_TenantID_Email_trgm";
                DROP INDEX IF EXISTS "IX_Customers_TenantID_PhoneDigits_trgm";
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_SalesOrders_Customers_TenantID_CustomerId",
                table: "SalesOrders");

            migrationBuilder.DropTable(
                name: "LoyaltySettings");

            migrationBuilder.DropTable(
                name: "LoyaltyTransactions");

            migrationBuilder.DropTable(
                name: "Customers");

            migrationBuilder.DropIndex(
                name: "IX_SalesOrders_TenantID_CustomerId_TransactionDateTime",
                table: "SalesOrders");

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrders_TenantID_CustomerId",
                table: "SalesOrders",
                columns: new[] { "TenantID", "CustomerId" });
        }
    }
}
