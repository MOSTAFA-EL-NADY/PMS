namespace PMS.SharedKernel.Dtos;

/// <summary>License states the desktop edition reports (stable codes, translated by the UI).</summary>
public static class LicenseStates
{
    /// <summary>The web edition: no license involved.</summary>
    public const string NotNeeded = "notNeeded";
    public const string Licensed = "licensed";
    public const string Trial = "trial";
    /// <summary>The trial is over and there's no license: reading and backups only.</summary>
    public const string TrialEnded = "trialEnded";
    /// <summary>The license's end date passed: reading and backups only.</summary>
    public const string Expired = "expired";

    public static bool CanChangeData(string state) => state is NotNeeded or Licensed or Trial;
}

/// <summary>Why a backup was made (stable codes).</summary>
public static class BackupKinds
{
    public const string Automatic = "automatic";
    public const string Manual = "manual";
    /// <summary>Made just before a restore replaced the data.</summary>
    public const string BeforeRestore = "beforeRestore";
    /// <summary>Made just before a new version changed the database.</summary>
    public const string BeforeUpdate = "beforeUpdate";

    public static readonly IReadOnlyList<string> All = [Automatic, Manual, BeforeRestore, BeforeUpdate];
}

/// <summary>What the app needs before sign-in: which edition, and whether this PC is set up yet. No data.</summary>
public class DesktopStatusDto
{
    public string Edition { get; set; } = string.Empty;
    public bool SetupRequired { get; set; }
    public string AppVersion { get; set; } = string.Empty;
    public string LicenseState { get; set; } = LicenseStates.NotNeeded;
    public DateTime? TrialEndsAt { get; set; }
}

public class LicenseStatusDto
{
    public string State { get; set; } = LicenseStates.NotNeeded;
    /// <summary>The code to send the seller for a license for this PC.</summary>
    public string ActivationCode { get; set; } = string.Empty;
    public string? Customer { get; set; }
    public string? LicenseId { get; set; }
    public DateTime? IssuedAt { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public DateTime? TrialEndsAt { get; set; }
    public bool CanChangeData { get; set; }
}

public class ActivateLicenseRequest
{
    /// <summary>The text of the license file the seller sent.</summary>
    public string License { get; set; } = string.Empty;
}

public class BackupDto
{
    public string Name { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public long SizeBytes { get; set; }
    public string Kind { get; set; } = BackupKinds.Manual;
    public string AppVersion { get; set; } = string.Empty;
}

public class BackupSettingsDto
{
    /// <summary>A second folder (a USB stick) that gets a copy of every backup. Null: none.</summary>
    public string? CopyFolder { get; set; }
    public bool AutomaticDaily { get; set; } = true;
    public int Retention { get; set; }
    public DateTime? LastBackupAt { get; set; }
    public DateTime? LastCopyAt { get; set; }
    /// <summary>An error code when the last copy to <see cref="CopyFolder"/> failed (the stick wasn't there).</summary>
    public string? LastCopyError { get; set; }
    public string BackupsFolder { get; set; } = string.Empty;
}

public class UpdateBackupSettingsRequest
{
    public string? CopyFolder { get; set; }
    public bool AutomaticDaily { get; set; } = true;
}

public class RecoveryKeyDto
{
    public string Key { get; set; } = string.Empty;
}

/// <summary>The owner forgot their password: the recovery key printed at setup proves it is them.</summary>
public class RecoverPasswordRequest
{
    public string Email { get; set; } = string.Empty;
    public string RecoveryKey { get; set; } = string.Empty;
    public string NewPassword { get; set; } = string.Empty;
}

/// <summary>A file the API hands back for download (the support logs zip).</summary>
public class FileDownloadDto
{
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = "application/octet-stream";
    public byte[] Content { get; set; } = [];
}
