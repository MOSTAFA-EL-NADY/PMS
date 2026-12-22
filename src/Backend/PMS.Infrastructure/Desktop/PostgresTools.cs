using System.Text.RegularExpressions;
using Microsoft.Extensions.Configuration;
using Npgsql;
using PMS.SharedKernel.Settings;

namespace PMS.Infrastructure.Desktop;

/// <summary>
/// pg_dump / pg_restore and the database swap a restore needs, against the database the API uses
/// (from <c>ConnectionStrings:Postgres</c>: the bundled server, or a developer's/CI server).
/// </summary>
public sealed partial class PostgresTools
{
    private static readonly TimeSpan ToolTimeout = TimeSpan.FromHours(1);
    private const string MaintenanceDatabase = "postgres";
    private readonly NpgsqlConnectionStringBuilder _connection;
    private readonly string _bin;

    public PostgresTools(IConfiguration configuration, DesktopSettings settings)
    {
        _connection = new NpgsqlConnectionStringBuilder(configuration.GetConnectionString("Postgres")
            ?? throw new InvalidOperationException("Missing connection string 'Postgres'."));
        _bin = settings.ManagedPostgres || !string.IsNullOrWhiteSpace(settings.PostgresBinPath)
            ? settings.ResolvePostgresBinPath()
            : string.Empty;
        if (!SafeName().IsMatch(DatabaseName))
            throw new InvalidOperationException("The database name may hold only letters, digits and underscores.");
    }

    public string DatabaseName => _connection.Database ?? DesktopSettings.DefaultDatabaseName;

    /// <summary>Custom-format dump of the whole database (schema + data), compressed.</summary>
    public Task<ProcessResult> DumpAsync(string file, CancellationToken ct)
        => ProcessRunner.RunAsync(ProcessRunner.Tool(_bin, "pg_dump"),
            [.. ConnectionArguments(DatabaseName), "--format=custom", "--compress=6", "--no-owner", "--no-privileges", "--file=" + file],
            Environment(), ToolTimeout, ct);

    /// <summary>
    /// Restores <paramref name="dumpFile"/> into a new database, then swaps it in for the current one.
    /// If the restore fails the current database is untouched.
    /// </summary>
    public async Task<ProcessResult> RestoreAndSwapAsync(string dumpFile, CancellationToken ct)
    {
        var restoring = DatabaseName + "_restoring";
        await ExecuteAsync($"DROP DATABASE IF EXISTS \"{restoring}\" WITH (FORCE)", ct);
        await ExecuteAsync($"CREATE DATABASE \"{restoring}\"", ct);

        var result = await ProcessRunner.RunAsync(ProcessRunner.Tool(_bin, "pg_restore"),
            [.. ConnectionArguments(restoring), "--no-owner", "--no-privileges", "--exit-on-error", "--single-transaction", dumpFile],
            Environment(), ToolTimeout, ct);
        if (!result.Succeeded)
        {
            await ExecuteAsync($"DROP DATABASE IF EXISTS \"{restoring}\" WITH (FORCE)", ct);
            return result;
        }

        // Every pooled connection points at the old database: close them before it goes away.
        NpgsqlConnection.ClearAllPools();
        await ExecuteAsync($"DROP DATABASE IF EXISTS \"{DatabaseName}\" WITH (FORCE)", ct);
        await ExecuteAsync($"ALTER DATABASE \"{restoring}\" RENAME TO \"{DatabaseName}\"", ct);
        NpgsqlConnection.ClearAllPools();
        return result;
    }

    private async Task ExecuteAsync(string sql, CancellationToken ct)
    {
        var builder = new NpgsqlConnectionStringBuilder(_connection.ConnectionString) { Database = MaintenanceDatabase, Pooling = false };
        await using var connection = new NpgsqlConnection(builder.ConnectionString);
        await connection.OpenAsync(ct);
        // Identifiers only (checked by SafeName); nothing typed by a user reaches this text.
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(ct);
    }

    private IEnumerable<string> ConnectionArguments(string database) =>
    [
        "--host=" + (_connection.Host ?? "127.0.0.1"),
        "--port=" + _connection.Port.ToString(System.Globalization.CultureInfo.InvariantCulture),
        "--username=" + (_connection.Username ?? DesktopSettings.DefaultDatabaseUser),
        "--dbname=" + database,
        "--no-password",
    ];

    private Dictionary<string, string> Environment() => new() { ["PGPASSWORD"] = _connection.Password ?? string.Empty };

    [GeneratedRegex("^[A-Za-z0-9_]+$")]
    private static partial Regex SafeName();
}
