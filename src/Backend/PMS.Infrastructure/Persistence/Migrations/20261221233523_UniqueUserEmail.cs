using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PMS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class UniqueUserEmail : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Stop with a clear message, before any change, when two accounts share an email
            // (ignoring case and spaces): the unique index below could not be built, and someone
            // has to decide which account keeps it. Find them with:
            //   SELECT lower(trim("Email")), count(*) FROM "Users" GROUP BY 1 HAVING count(*) > 1;
            migrationBuilder.Sql("""
                DO $$
                DECLARE duplicates integer;
                BEGIN
                    SELECT count(*) INTO duplicates FROM (
                        SELECT lower(trim("Email")) FROM "Users" GROUP BY 1 HAVING count(*) > 1
                    ) AS shared;
                    IF duplicates > 0 THEN
                        RAISE EXCEPTION 'UniqueUserEmail: % email address(es) belong to more than one user. Give each account its own email, then run the migration again. Find them with: SELECT lower(trim("Email")), count(*) FROM "Users" GROUP BY 1 HAVING count(*) > 1;', duplicates;
                    END IF;
                END $$;
                """);

            migrationBuilder.DropIndex(
                name: "IX_Users_Email",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "IX_Users_TenantID_Email",
                table: "Users");

            migrationBuilder.CreateIndex(
                name: "IX_Users_Email",
                table: "Users",
                column: "Email",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Users_Email",
                table: "Users");

            migrationBuilder.CreateIndex(
                name: "IX_Users_Email",
                table: "Users",
                column: "Email");

            migrationBuilder.CreateIndex(
                name: "IX_Users_TenantID_Email",
                table: "Users",
                columns: new[] { "TenantID", "Email" },
                unique: true);
        }
    }
}
