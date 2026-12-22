using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32;
using PMS.SharedKernel.Licensing;

namespace PMS.Infrastructure.Desktop;

/// <summary>This PC's three identifying parts, hashed into an <see cref="ActivationCode"/>.</summary>
public interface IMachineFingerprint
{
    ActivationCode Current();
}

/// <summary>
/// Windows: the machine id Windows made at install (<c>MachineGuid</c>), the motherboard's maker and
/// model, and the system drive's volume serial. Another OS (CI, a developer's Linux box): its
/// machine id, the board's DMI name and the host name. Reading fails quietly to an empty part, which
/// simply won't match.
/// </summary>
public sealed class MachineFingerprint : IMachineFingerprint
{
    private ActivationCode? _cached;

    public ActivationCode Current() => _cached ??= ActivationCode.FromComponents(
        OperatingSystem.IsWindows() ? WindowsParts() : OtherParts());

    [SupportedOSPlatform("windows")]
    private static List<string> WindowsParts()
    {
        string Registry(string path, string name)
        {
            try
            {
                using var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(path);
                return key?.GetValue(name)?.ToString() ?? string.Empty;
            }
            catch (Exception e) when (e is System.Security.SecurityException or UnauthorizedAccessException or IOException)
            {
                return string.Empty;
            }
        }

        var machineGuid = Registry(@"SOFTWARE\Microsoft\Cryptography", "MachineGuid");
        const string bios = @"HARDWARE\DESCRIPTION\System\BIOS";
        var board = string.Join("|", Registry(bios, "BaseBoardManufacturer"), Registry(bios, "BaseBoardProduct"),
            Registry(bios, "SystemManufacturer"), Registry(bios, "SystemProductName"));
        return [machineGuid, board, SystemVolumeSerial()];
    }

    [SupportedOSPlatform("windows")]
    private static string SystemVolumeSerial()
    {
        var root = Path.GetPathRoot(Environment.GetFolderPath(Environment.SpecialFolder.System)) ?? @"C:\";
        return GetVolumeInformation(root, null, 0, out var serial, out _, out _, null, 0)
            ? serial.ToString("X8", System.Globalization.CultureInfo.InvariantCulture)
            : string.Empty;
    }

    private static List<string> OtherParts()
    {
        static string Read(string path)
        {
            try { return File.Exists(path) ? File.ReadAllText(path).Trim() : string.Empty; }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return string.Empty; }
        }

        return [Read("/etc/machine-id"), Read("/sys/class/dmi/id/board_name") + "|" + Read("/sys/class/dmi/id/product_name"),
            Environment.MachineName];
    }

    // DllImport, not LibraryImport: the generated marshalling needs unsafe code in this project.
#pragma warning disable SYSLIB1054
    [DllImport("kernel32.dll", EntryPoint = "GetVolumeInformationW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetVolumeInformation(string rootPathName, char[]? volumeNameBuffer, int volumeNameSize,
        out uint volumeSerialNumber, out uint maximumComponentLength, out uint fileSystemFlags, char[]? fileSystemNameBuffer, int nFileSystemNameSize);
#pragma warning restore SYSLIB1054
}
