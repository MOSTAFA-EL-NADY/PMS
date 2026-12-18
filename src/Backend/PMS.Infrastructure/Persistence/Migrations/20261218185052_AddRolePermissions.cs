using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PMS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddRolePermissions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Code",
                table: "Roles",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<bool>(
                name: "IsSystem",
                table: "Roles",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            // Existing roles were identified by name; their name becomes the stable code.
            migrationBuilder.Sql("""
                UPDATE "Roles" SET "Code" = "Name", "IsSystem" = "Name" IN ('Admin', 'Manager', 'Cashier');
                """);

            migrationBuilder.CreateIndex(
                name: "IX_Roles_TenantID_Code",
                table: "Roles",
                columns: new[] { "TenantID", "Code" },
                unique: true);

            migrationBuilder.CreateTable(
                name: "RolePermissions",
                columns: table => new
                {
                    TenantID = table.Column<Guid>(type: "uuid", nullable: false),
                    RoleId = table.Column<Guid>(type: "uuid", nullable: false),
                    PermissionKey = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RolePermissions", x => new { x.TenantID, x.RoleId, x.PermissionKey });
                    table.ForeignKey(
                        name: "FK_RolePermissions_Roles_TenantID_RoleId",
                        columns: x => new { x.TenantID, x.RoleId },
                        principalTable: "Roles",
                        principalColumns: new[] { "TenantID", "Id" },
                        onDelete: ReferentialAction.Cascade);
                });

            // Every existing tenant's system roles get their default permissions. The keys are
            // written out as they stood when RBAC shipped (DefaultRolePermissions), not read from
            // code, so this migration means the same thing forever. Every existing user is an Admin,
            // and Admin gets every key, so nobody loses access.
            migrationBuilder.Sql("""
                INSERT INTO "RolePermissions" ("TenantID", "RoleId", "PermissionKey")
                SELECT r."TenantID", r."Id", k.key
                FROM "Roles" r
                CROSS JOIN LATERAL unnest(CASE r."Code"
                    WHEN 'Admin' THEN ARRAY['pos.sell', 'pos.discount.manual', 'pos.discount.unlimited', 'sales.view.all', 'sales.void', 'returns.create', 'customers.manage', 'loyalty.adjust', 'catalog.manage', 'catalog.cost.view', 'pricing.manage', 'inventory.view', 'inventory.adjust', 'inventory.transfer', 'purchasing.manage', 'purchasing.receive', 'purchasing.pay', 'expenses.manage', 'reports.sales', 'reports.profit', 'stores.manage', 'settings.manage', 'users.manage']
                    WHEN 'Manager' THEN ARRAY['pos.sell', 'pos.discount.manual', 'pos.discount.unlimited', 'sales.view.all', 'sales.void', 'returns.create', 'customers.manage', 'loyalty.adjust', 'catalog.manage', 'catalog.cost.view', 'pricing.manage', 'inventory.view', 'inventory.adjust', 'inventory.transfer', 'purchasing.manage', 'purchasing.receive', 'reports.sales', 'users.manage']
                    WHEN 'Cashier' THEN ARRAY['pos.sell', 'pos.discount.manual', 'returns.create', 'customers.manage', 'inventory.view']
                    ELSE ARRAY[]::text[] END) AS k(key)
                ON CONFLICT DO NOTHING;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RolePermissions");

            migrationBuilder.DropIndex(
                name: "IX_Roles_TenantID_Code",
                table: "Roles");

            migrationBuilder.DropColumn(
                name: "Code",
                table: "Roles");

            migrationBuilder.DropColumn(
                name: "IsSystem",
                table: "Roles");
        }
    }
}
