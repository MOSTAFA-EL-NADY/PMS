using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using PMS.SharedKernel.Settings;

namespace PMS.Infrastructure.Desktop;

/// <summary>What the desktop edition keeps secret on the PC.</summary>
public sealed class DesktopSecrets
{
    /// <summary>The key the API signs sign-in tokens with (made at first run).</summary>
    public string? JwtKey { get; set; }
    /// <summary>The password of the bundled PostgreSQL's only user (made at first run).</summary>
    public string? PostgresPassword { get; set; }
    public int? PostgresPort { get; set; }
    /// <summary>The recovery key: opens backups, lets the owner set a new password.</summary>
    public string? RecoveryKey { get; set; }
}

/// <summary>
/// The secrets file (<c>config/secrets.dat</c> under the data folder). On Windows it is encrypted
/// with DPAPI for this machine, so a copy of the file is useless on another PC; elsewhere (CI, a
/// developer's Linux box) it is plain JSON readable only by its owner. Nothing in it is logged.
/// </summary>
public sealed class DesktopSecretStore
{
    public const string FileName = "secrets.dat";
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("PMS.Desktop.Secrets.v1");
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly string _path;
    private readonly Lock _gate = new();
    private DesktopSecrets _secrets;

    private DesktopSecretStore(string path, DesktopSecrets secrets)
    {
        _path = path;
        _secrets = secrets;
    }

    public static DesktopSecretStore Open(DesktopSettings settings)
    {
        var folder = settings.Folder(DesktopSettings.ConfigFolder);
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, FileName);
        var secrets = File.Exists(path) ? Read(path) : new DesktopSecrets();
        return new DesktopSecretStore(path, secrets);
    }

    /// <summary>Reads a value, making and saving it the first time.</summary>
    public string GetOrCreate(Func<DesktopSecrets, string?> get, Action<DesktopSecrets, string> set, Func<string> create)
    {
        lock (_gate)
        {
            var value = get(_secrets);
            if (!string.IsNullOrEmpty(value)) return value;
            value = create();
            set(_secrets, value);
            Write();
            return value;
        }
    }

    public T Read<T>(Func<DesktopSecrets, T> get)
    {
        lock (_gate) return get(_secrets);
    }

    public void Update(Action<DesktopSecrets> change)
    {
        lock (_gate)
        {
            change(_secrets);
            Write();
        }
    }

    public static string NewSecret(int bytes) => Convert.ToBase64String(RandomNumberGenerator.GetBytes(bytes));

    private static DesktopSecrets Read(string path)
    {
        var bytes = File.ReadAllBytes(path);
        if (OperatingSystem.IsWindows())
            bytes = ProtectedData.Unprotect(bytes, Entropy, DataProtectionScope.LocalMachine);
        return JsonSerializer.Deserialize<DesktopSecrets>(bytes, Json) ?? new DesktopSecrets();
    }

    private void Write()
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(_secrets, Json);
        if (OperatingSystem.IsWindows())
            bytes = ProtectedData.Protect(bytes, Entropy, DataProtectionScope.LocalMachine);
        var temp = _path + ".tmp";
        File.WriteAllBytes(temp, bytes);
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(temp, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        File.Move(temp, _path, overwrite: true);
    }
}
