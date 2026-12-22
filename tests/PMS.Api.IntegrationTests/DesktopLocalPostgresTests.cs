using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using PMS.Infrastructure.Desktop;
using PMS.SharedKernel.Settings;
using Xunit;

namespace PMS.Api.IntegrationTests;

/// <summary>
/// The desktop edition's own PostgreSQL: made on first run, started, used, stopped, started again
/// after a "power cut" (a stale lock file). Needs PostgreSQL's binaries (<c>PMS_TEST_PG_BIN</c>) and
/// a user that isn't root (initdb refuses root); CI's desktop job has both. Without them it does nothing.
/// </summary>
[Trait("Category", "DesktopTools")]
public class DesktopLocalPostgresTests
{
    [Fact]
    public async Task TheBundledDatabase_StartsOnLoopback_KeepsData_AndSurvivesAStaleLockFile()
    {
        var bin = Environment.GetEnvironmentVariable(DesktopWebApplicationFactory.PostgresBinVariable);
        if (string.IsNullOrWhiteSpace(bin) || Environment.UserName == "root") return;

        var root = Path.Combine(Path.GetTempPath(), $"pms-pg-{Guid.NewGuid():N}");
        var settings = new DesktopSettings { DataRoot = root, PostgresBinPath = bin };
        var postgres = new LocalPostgres(settings, DesktopSecretStore.Open(settings), NullLogger.Instance);
        try
        {
            var connection = await postgres.EnsureStartedAsync(CancellationToken.None);
            var builder = new NpgsqlConnectionStringBuilder(connection);
            Assert.Equal("127.0.0.1", builder.Host);
            Assert.False(string.IsNullOrEmpty(builder.Password));

            await ExecuteAsync(connection, "postgres", "CREATE DATABASE pms");
            await ExecuteAsync(connection, "pms", "CREATE TABLE t (name text); INSERT INTO t VALUES ('محل')");
            // ICU's root collation: lower() works beyond ASCII.
            Assert.Equal("école", await ScalarAsync(connection, "pms", "SELECT lower('ÉCOLE')"));

            await postgres.StopAsync(CancellationToken.None);
            // A power cut leaves the lock file behind.
            await File.WriteAllTextAsync(Path.Combine(postgres.DataFolder, "postmaster.pid"), "99999\n");
            var again = await postgres.EnsureStartedAsync(CancellationToken.None);
            Assert.Equal("محل", await ScalarAsync(again, "pms", "SELECT name FROM t"));
            // The password works only from this PC: the trust rules allow 127.0.0.1 and nothing else.
            Assert.Contains("host all all 127.0.0.1/32 scram-sha-256",
                await File.ReadAllTextAsync(Path.Combine(postgres.DataFolder, "pg_hba.conf")));
        }
        finally
        {
            await postgres.StopAsync(CancellationToken.None);
            try { Directory.Delete(root, recursive: true); } catch (IOException) { }
        }
    }

    private static async Task ExecuteAsync(string connection, string database, string sql)
    {
        await using var conn = new NpgsqlConnection(new NpgsqlConnectionStringBuilder(connection) { Database = database, Pooling = false }.ConnectionString);
        await conn.OpenAsync();
        await using var command = new NpgsqlCommand(sql, conn);
        await command.ExecuteNonQueryAsync();
    }

    private static async Task<string?> ScalarAsync(string connection, string database, string sql)
    {
        await using var conn = new NpgsqlConnection(new NpgsqlConnectionStringBuilder(connection) { Database = database, Pooling = false }.ConnectionString);
        await conn.OpenAsync();
        await using var command = new NpgsqlCommand(sql, conn);
        return (await command.ExecuteScalarAsync())?.ToString();
    }
}
