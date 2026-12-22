namespace PMS.SharedKernel.Settings;

/// <summary>
/// The desktop edition's settings (section <c>Desktop</c>). Read only when
/// <see cref="EditionSettings.IsDesktop"/>. The launcher passes them as environment variables
/// (<c>Desktop__ParentProcessId</c>…); everything has a default that works on a shop's PC.
/// </summary>
public class DesktopSettings
{
    public const string SectionName = "Desktop";

    /// <summary>Folder names under <see cref="DataRoot"/>.</summary>
    public const string PostgresDataFolder = "pgdata";
    public const string MediaFolder = "media";
    public const string LogsFolder = "logs";
    public const string BackupsFolder = "backups";
    public const string ConfigFolder = "config";
    public const string TempFolder = "temp";

    public const string DefaultDatabaseName = "pms";
    public const string DefaultDatabaseUser = "pms";
    public const int DefaultBackupRetention = 14;
    public const int DefaultBackupCheckMinutes = 60;
    public const int DefaultTrialDays = 14;
    public const int DefaultMaxRestoreUploadMegabytes = 4096;
    public const int DefaultPostgresStartSeconds = 60;
    public const int DefaultParentCheckSeconds = 2;
    /// <summary>A sign-in lasts a working day on the shop's PC (the web keeps <c>Jwt:ExpiryMinutes</c>).</summary>
    public const int DefaultTokenExpiryMinutes = 720;
    /// <summary>The API's port on 127.0.0.1 (the launcher passes a free one).</summary>
    public const int DefaultPort = 5180;

    /// <summary>
    /// Where everything the shop owns lives: the database, media, logs, backups and the protected
    /// secrets. Empty: <c>%ProgramData%\PMS</c> on Windows, <c>~/.local/share/pms</c> elsewhere.
    /// </summary>
    public string? DataRoot { get; set; }

    /// <summary>The desktop build of the Angular app. Empty: <c>wwwroot</c> next to the API.</summary>
    public string? WebRoot { get; set; }

    /// <summary>
    /// The API starts and stops its own PostgreSQL from <see cref="PostgresBinPath"/>. False (CI,
    /// a developer's machine): it uses <c>ConnectionStrings:Postgres</c> like the web edition.
    /// </summary>
    public bool ManagedPostgres { get; set; } = true;

    /// <summary>PostgreSQL's <c>bin</c> folder. Empty: <c>pgsql/bin</c> beside the API's folder.</summary>
    public string? PostgresBinPath { get; set; }

    /// <summary>The API listens on 127.0.0.1 on this port and nowhere else.</summary>
    public int Port { get; set; } = DefaultPort;

    public string DatabaseName { get; set; } = DefaultDatabaseName;
    public string DatabaseUser { get; set; } = DefaultDatabaseUser;
    public int PostgresStartSeconds { get; set; } = DefaultPostgresStartSeconds;

    /// <summary>The launcher's process id: when it goes away the API shuts down (and stops PostgreSQL).</summary>
    public int? ParentProcessId { get; set; }

    /// <summary>The launcher closes the API's standard input to ask it to shut down gracefully.</summary>
    public bool StopOnStdinClose { get; set; }

    public int ParentCheckSeconds { get; set; } = DefaultParentCheckSeconds;

    /// <summary>How many automatic backups are kept in each folder; older ones are deleted.</summary>
    public int BackupRetention { get; set; } = DefaultBackupRetention;

    /// <summary>How often the API checks whether today's automatic backup is done.</summary>
    public int BackupCheckMinutes { get; set; } = DefaultBackupCheckMinutes;

    /// <summary>Days the desktop edition works before it needs a license (counted from setup).</summary>
    public int TrialDays { get; set; } = DefaultTrialDays;

    public int MaxRestoreUploadMegabytes { get; set; } = DefaultMaxRestoreUploadMegabytes;

    public int TokenExpiryMinutes { get; set; } = DefaultTokenExpiryMinutes;

    /// <summary>The version the launcher shows (its package version). Empty: the API's own version.</summary>
    public string? AppVersion { get; set; }

    public string ResolveDataRoot()
    {
        if (!string.IsNullOrWhiteSpace(DataRoot)) return Path.GetFullPath(DataRoot);
        return OperatingSystem.IsWindows()
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "PMS")
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "share", "pms");
    }

    public string ResolveWebRoot()
        => string.IsNullOrWhiteSpace(WebRoot) ? Path.Combine(AppContext.BaseDirectory, "wwwroot") : Path.GetFullPath(WebRoot);

    public string ResolvePostgresBinPath()
        => string.IsNullOrWhiteSpace(PostgresBinPath)
            ? Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "pgsql", "bin"))
            : Path.GetFullPath(PostgresBinPath);

    public string Folder(string name) => Path.Combine(ResolveDataRoot(), name);
}
