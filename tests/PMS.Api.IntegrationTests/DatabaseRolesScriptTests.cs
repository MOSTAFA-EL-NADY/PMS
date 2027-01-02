using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using PMS.Domain.Entities;
using PMS.Infrastructure.Persistence;

namespace PMS.Api.IntegrationTests;

/// <summary>
/// scripts/db/roles.sql gives the shops API and the admin API their own database logins. Run with
/// psql against a migrated database: the shops' login reads the admins' emails and nothing else of
/// theirs, the admin's login can't rewrite the audit log. Needs PostgreSQL's psql
/// (<c>PMS_TEST_PG_BIN</c>), like the desktop tests, so it shares their trait.
/// </summary>
[Trait("Category", "DesktopTools")]
public class DatabaseRolesScriptTests : IClassFixture<CustomWebApplicationFactory>
{
    private const string RolePassword = "role-test-password";
    private readonly CustomWebApplicationFactory _factory;

    public DatabaseRolesScriptTests(CustomWebApplicationFactory factory) => _factory = factory;

    [Fact]
    public async Task EachApi_GetsOnlyWhatItNeeds()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        string app = $"pms_app_{suffix}", admin = $"pms_admin_{suffix}";
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.PlatformAdmins.Add(new PlatformAdmin { Email = $"a-{suffix}@pms.test", Name = "x", PasswordHash = "secret-hash" });
            db.PlatformAuditLog.Add(new PlatformAuditEntry { Action = "admin.created" });
            await db.SaveChangesAsync();
        }

        try
        {
            RunScript(app, admin);
            RunScript(app, admin); // runs again after every deploy: must not fail the second time
            await ExecAsync(null, $"ALTER ROLE {app} PASSWORD '{RolePassword}'; ALTER ROLE {admin} PASSWORD '{RolePassword}';");

            // The shops' login: its own tables, the admins' emails, nothing else of theirs.
            await ExecAsync(app, "SELECT count(*) FROM \"Products\"");
            await ExecAsync(app, "SELECT EXISTS (SELECT 1 FROM \"PlatformAdmins\" WHERE \"Email\" = 'x')");
            await AssertDeniedAsync(app, "SELECT \"PasswordHash\" FROM \"PlatformAdmins\"");
            await AssertDeniedAsync(app, "SELECT count(*) FROM \"PlatformAuditLog\"");
            await AssertDeniedAsync(app, "SELECT count(*) FROM \"PlatformTenantNotes\"");
            await AssertDeniedAsync(app, "DELETE FROM \"__EFMigrationsHistory\"");
            // Subscriptions: read, and the trial made at registration; a shop can never extend itself.
            await ExecAsync(app, "SELECT count(*) FROM \"Plans\" JOIN \"TenantSubscriptions\" ON true JOIN \"PlatformSettings\" ON true");
            await AssertDeniedAsync(app, "UPDATE \"TenantSubscriptions\" SET \"CurrentPeriodEnd\" = NULL WHERE false");
            await AssertDeniedAsync(app, "UPDATE \"Plans\" SET \"PriceMonthly\" = 1 WHERE false");
            await AssertDeniedAsync(app, "UPDATE \"PlatformSettings\" SET \"GraceDays\" = 99 WHERE false");
            // Payments: a shop reports and reads them, never confirms its own.
            await ExecAsync(app, "SELECT count(*) FROM \"SubscriptionPayments\"");
            await AssertDeniedAsync(app, "UPDATE \"SubscriptionPayments\" SET \"Status\" = 'confirmed' WHERE false");
            await AssertDeniedAsync(app, "DELETE FROM \"SubscriptionPayments\" WHERE false");

            // The admin's login: reads everything, writes its own tables, never rewrites the audit log.
            await ExecAsync(admin, "SELECT count(*) FROM \"SalesOrders\"");
            await ExecAsync(admin, "UPDATE \"PlatformAdmins\" SET \"FailedSignIns\" = 0");
            await AssertDeniedAsync(admin, "UPDATE \"PlatformAuditLog\" SET \"Action\" = 'x'");
            await AssertDeniedAsync(admin, "DELETE FROM \"PlatformAuditLog\"");
            await AssertDeniedAsync(admin, "DELETE FROM \"Products\"");
            // Of the shops' rows, only what suspending a shop and turning a user off change.
            await ExecAsync(admin, "UPDATE \"Tenants\" SET \"IsActive\" = \"IsActive\", \"SuspendedAt\" = NULL, \"SuspendReasonCode\" = NULL WHERE false");
            await ExecAsync(admin, "UPDATE \"Users\" SET \"IsActive\" = \"IsActive\" WHERE false");
            await AssertDeniedAsync(admin, "UPDATE \"Tenants\" SET \"Name\" = 'x' WHERE false");
            await AssertDeniedAsync(admin, "UPDATE \"Users\" SET \"PasswordHash\" = 'x' WHERE false");
            await AssertDeniedAsync(admin, "UPDATE \"PasswordResetTokens\" SET \"UsedAt\" = NULL WHERE false");
            // ... and subscriptions, plans and the platform settings, never deleted.
            await ExecAsync(admin, "UPDATE \"TenantSubscriptions\" SET \"CurrentPeriodEnd\" = \"CurrentPeriodEnd\" WHERE false");
            await ExecAsync(admin, "UPDATE \"Plans\" SET \"PriceMonthly\" = \"PriceMonthly\" WHERE false");
            await ExecAsync(admin, "UPDATE \"PlatformSettings\" SET \"GraceDays\" = \"GraceDays\" WHERE false");
            await AssertDeniedAsync(admin, "DELETE FROM \"TenantSubscriptions\" WHERE false");
            await ExecAsync(admin, "UPDATE \"SubscriptionPayments\" SET \"Status\" = \"Status\" WHERE false");
            await ExecAsync(admin, "SELECT count(*) FROM \"PlatformNotices\"");
            await AssertDeniedAsync(admin, "DELETE FROM \"PlatformNotices\" WHERE false");
            await AssertDeniedAsync(app, "SELECT count(*) FROM \"PlatformNotices\"");
            await AssertDeniedAsync(admin, "DELETE FROM \"SubscriptionPayments\" WHERE false");
        }
        finally
        {
            NpgsqlConnection.ClearAllPools();
            await ExecAsync(null, $"DROP OWNED BY {app}, {admin}; DROP ROLE IF EXISTS {app}; DROP ROLE IF EXISTS {admin};");
        }
    }

    private void RunScript(string app, string admin)
    {
        var bin = Environment.GetEnvironmentVariable(DesktopWebApplicationFactory.PostgresBinVariable);
        Assert.False(string.IsNullOrWhiteSpace(bin), $"Set {DesktopWebApplicationFactory.PostgresBinVariable} to PostgreSQL's bin folder (psql).");
        var cs = new NpgsqlConnectionStringBuilder(_factory.ConnectionString);
        var script = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "scripts", "db", "roles.sql"));
        var psi = new ProcessStartInfo(Path.Combine(bin!, "psql"))
        {
            ArgumentList = { "-h", cs.Host!, "-p", cs.Port.ToString(System.Globalization.CultureInfo.InvariantCulture), "-U", cs.Username!, "-d", cs.Database!,
                "-v", $"app_role={app}", "-v", $"admin_role={admin}", "-f", script },
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        psi.Environment["PGPASSWORD"] = cs.Password;
        using var process = Process.Start(psi)!;
        var error = process.StandardError.ReadToEnd();
        process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        Assert.True(process.ExitCode == 0, "roles.sql failed: " + error);
    }

    private async Task ExecAsync(string? role, string sql)
    {
        var cs = new NpgsqlConnectionStringBuilder(_factory.ConnectionString);
        if (role is not null) { cs.Username = role; cs.Password = RolePassword; cs.Pooling = false; }
        await using var connection = new NpgsqlConnection(cs.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    private async Task AssertDeniedAsync(string role, string sql)
    {
        var ex = await Assert.ThrowsAsync<PostgresException>(() => ExecAsync(role, sql));
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, ex.SqlState);
    }
}
