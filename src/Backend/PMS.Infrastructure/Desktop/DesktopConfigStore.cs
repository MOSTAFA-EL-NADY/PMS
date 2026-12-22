using System.Text.Json;
using PMS.SharedKernel.Settings;

namespace PMS.Infrastructure.Desktop;

/// <summary>This PC's own choices and bookkeeping (not part of the shop's data, so a restore keeps them).</summary>
public sealed class DesktopConfig
{
    public string? BackupCopyFolder { get; set; }
    public bool AutomaticDailyBackup { get; set; } = true;
    public DateTime? LastBackupAt { get; set; }
    /// <summary>The business day (yyyy-MM-dd, main time zone) of the last automatic backup.</summary>
    public string? LastAutomaticBackupDay { get; set; }
    public DateTime? LastCopyAt { get; set; }
    public string? LastCopyError { get; set; }
    /// <summary>The latest time this PC has seen: a clock set back doesn't restart the trial.</summary>
    public DateTime? LastSeenUtc { get; set; }
}

/// <summary><c>config/desktop.json</c> under the data folder. Plain JSON: nothing in it is secret.</summary>
public sealed class DesktopConfigStore
{
    public const string FileName = "desktop.json";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };
    private readonly string _path;
    private readonly Lock _gate = new();
    private DesktopConfig _config;

    public DesktopConfigStore(DesktopSettings settings)
    {
        var folder = settings.Folder(DesktopSettings.ConfigFolder);
        Directory.CreateDirectory(folder);
        _path = Path.Combine(folder, FileName);
        _config = File.Exists(_path)
            ? JsonSerializer.Deserialize<DesktopConfig>(File.ReadAllText(_path), Json) ?? new DesktopConfig()
            : new DesktopConfig();
    }

    public T Read<T>(Func<DesktopConfig, T> get)
    {
        lock (_gate) return get(_config);
    }

    public void Update(Action<DesktopConfig> change)
    {
        lock (_gate)
        {
            change(_config);
            var temp = _path + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(_config, Json));
            File.Move(temp, _path, overwrite: true);
        }
    }
}
