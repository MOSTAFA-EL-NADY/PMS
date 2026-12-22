namespace PMS.Application.Features.DesktopSystem.Common;

/// <summary>Input limits of the desktop module.</summary>
public static class DesktopLimits
{
    /// <summary>A license file is a few hundred characters; this leaves room and refuses junk.</summary>
    public const int LicenseFileMaxLength = 8_000;
    /// <summary>A Windows path (long paths included) to the backup copy folder.</summary>
    public const int FolderPathMaxLength = 1_000;
    /// <summary>Backup file names are generated (<c>pms-backup-…pmsbak</c>); anything longer isn't one.</summary>
    public const int BackupNameMaxLength = 120;
}
