using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PMS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class GrantSystemManage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Desktop edition: backups, restore, license and support logs. The owner's role only.
            migrationBuilder.Sql("""
                INSERT INTO "RolePermissions" ("TenantID", "RoleId", "PermissionKey")
                SELECT r."TenantID", r."Id", 'system.manage'
                FROM "Roles" r
                WHERE r."Code" = 'Admin'
                ON CONFLICT DO NOTHING;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""DELETE FROM "RolePermissions" WHERE "PermissionKey" = 'system.manage';""");
        }
    }
}
