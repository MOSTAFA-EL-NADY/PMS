using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PMS.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Branch names and category names become unique per tenant ignoring case, backed by the
    /// database (regression B09: two saves at the same moment both passed the handlers' check).
    /// Expression indexes, so they live here only, like the suppliers' one.
    ///
    /// Two branches or two categories that already share a name (only a save at the same moment
    /// could make them) keep the older one's name and the others get " (2)", " (3)"… so that
    /// the index can be built and the app starts; staff can rename them afterwards.
    /// </summary>
    public partial class UniqueStoreAndCategoryNames : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            foreach (var (table, maxLength) in new[] { ("Stores", 200), ("Categories", 100) })
            {
                migrationBuilder.Sql($"""
                    WITH ranked AS (
                        SELECT "Id", row_number() OVER (
                            PARTITION BY "TenantID", lower("Name") ORDER BY "CreatedAt", "Id") AS n
                        FROM "{table}")
                    UPDATE "{table}" AS t
                    SET "Name" = left(t."Name", {maxLength} - length(' (' || r.n || ')')) || ' (' || r.n || ')'
                    FROM ranked AS r
                    WHERE r."Id" = t."Id" AND r.n > 1;
                    """);
                migrationBuilder.Sql(
                    $"CREATE UNIQUE INDEX \"IX_{table}_TenantID_LowerName\" ON \"{table}\" (\"TenantID\", lower(\"Name\"));");
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP INDEX IF EXISTS \"IX_Categories_TenantID_LowerName\";");
            migrationBuilder.Sql("DROP INDEX IF EXISTS \"IX_Stores_TenantID_LowerName\";");
        }
    }
}
