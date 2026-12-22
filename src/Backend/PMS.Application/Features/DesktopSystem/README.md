# DesktopSystem

The system side of the **desktop offline edition**: one shop on one Windows PC, with no internet and no network. The same code runs in both editions. `Hosting:Mode=Desktop` (from `appsettings.Desktop.json`, environment `Desktop`) turns the desktop parts on, and `Common/Interfaces/IEditionInfo` is the only place code asks which edition it is in. On the web edition every request here except `GetDesktopStatus` answers 404 `DESKTOP.NOT_AVAILABLE` (`Common/Desktop/WebEditionDesktopServices`, and `[DesktopOnly]` on the controller). Plan: `docs/desktop-implementation-plan.md` (PR #75).

The desktop services behind these use cases live in `PMS.Infrastructure/Desktop/`. That folder holds the bundled PostgreSQL (`LocalPostgres`), backups (`BackupService`, `BackupCrypto`, `PostgresTools`), the recovery key, secrets (`DesktopSecretStore`, with DPAPI on Windows), the license (`LicenseService`, `MachineFingerprint`) and log export. Hosting lives in `PMS.Api/Desktop/`: Kestrel on 127.0.0.1, the SPA served with a strict CSP, the watchdog on the Electron process and the daily backup.

## Endpoints

Controller: `Api/Controllers/DesktopController.cs` (`api/desktop`).

| Method | Route | Request | Permission | Returns |
|---|---|---|---|---|
| GET | `/api/desktop/status` | `GetDesktopStatusQuery` | anonymous (both editions) | `DesktopStatusDto`: edition, `setupRequired`, license state, version |
| POST | `/api/desktop/setup/restore` | `RestoreAtSetupCommand` (multipart: `backup`, `recoveryKey`) | anonymous, only while no shop exists; rate limit `auth` | 204 |
| POST | `/api/desktop/recover-password` | `RecoverPasswordCommand` (`email`, `recoveryKey`, `newPassword`) | anonymous; rate limit `auth` | 204 |
| GET | `/api/desktop/recovery-key` | `GetRecoveryKeyQuery` | `system.manage` | `RecoveryKeyDto` |
| GET | `/api/desktop/backups` | `GetBackupsQuery` (paged) | `system.manage` | `PagedResult<BackupDto>` |
| POST | `/api/desktop/backups` | `CreateBackupCommand` | `system.manage` | `BackupDto` |
| POST | `/api/desktop/backups/{name}/restore` | `RestoreBackupCommand` | `system.manage` | 204 |
| POST | `/api/desktop/backups/restore` | `RestoreUploadedBackupCommand` (multipart) | `system.manage` | 204 |
| GET / PUT | `/api/desktop/backup-settings` | `GetBackupSettingsQuery` / `UpdateBackupSettingsCommand` | `system.manage` | `BackupSettingsDto` |
| GET / POST | `/api/desktop/license` | `GetLicenseStatusQuery` / `ActivateLicenseCommand` | `system.manage` | `LicenseStatusDto` |
| GET | `/api/desktop/logs/export` | `ExportLogsQuery` | `system.manage` | a zip file of the log folder |

`system.manage` is a new permission (Admin only, `DefaultRolePermissions`). Migration `GrantSystemManage` grants it to every existing tenant's Admin role.

Two Identity requests change on the desktop. `RegisterTenantCommand` works once only: once a shop exists, it answers `DESKTOP.SETUP_ALREADY_DONE`. `ForgotPasswordCommand` answers `DESKTOP.EMAIL_RESET_UNAVAILABLE`, since the desktop has no email. The recovery key takes its place.

## Use cases

- `GetDesktopStatus`: the edition, whether setup is still needed (no tenant yet), the license state and the app version. The frontend's guards use it to choose between `/setup` and `/login`.
- `RestoreAtSetup`: on a new PC, before setup, brings a shop back from a `.pmsbak` file and the recovery key it was made with.
- `RecoverPassword`: resets the shop owner's password with the recovery key. A wrong key and an email that isn't the owner's get the same error. It bumps `SessionVersion`, so old sign-ins end.
- `GetRecoveryKey`: shows the key again (Settings → Backups), for printing.
- `CreateBackup` / `GetBackups` / `RestoreBackup` / `RestoreUploadedBackup`: a manual backup, the list (paged with `IPaginator.Paginate` over the folder's files), and a restore from the list or from a file. Every restore makes a `beforeRestore` backup first.
- `GetBackupSettings` / `UpdateBackupSettings`: an optional copy folder, such as a USB stick, where each backup is also written. It must be a full path.
- `GetLicenseStatus` / `ActivateLicense`: the trial or license state, the PC's activation code and pasting a license file.
- `ExportLogs`: a zip of the log folder for support. Nothing is sent anywhere.
- `Common/LicenseBehavior` (MediatR, right after `AuthorizationBehavior`): when the trial is over or the license has expired, every `*Command` is refused with 403 `LICENSE.REQUIRED`. Queries still run, so reports, lists and exports keep working. Requests marked `[AllowedWithoutLicense]` also still run (backups, restore, license, password recovery), and so do anonymous requests and changing a temporary password.

## Tables

No new tables. Desktop state lives in files under the data folder (`%ProgramData%\PMS`, `Desktop:DataRoot`):
- `config/secrets.dat`: the JWT key, the database password and port, and the recovery key. On Windows it is protected with DPAPI LocalMachine.
- `config/desktop.json`: the backup copy folder, the last backup day, the license file and the last time seen (a guard against the clock being set back).
- `backups/*.pmsbak`, `pgdata/`, `media/`, `logs/` and `temp/`.

The trial starts from `Tenants.CreatedAt`.

## Business rules

| Rule | Error code | Where |
|---|---|---|
| Desktop requests on the web edition | `DESKTOP.NOT_AVAILABLE` (404) | `WebEditionDesktopServices`, `[DesktopOnly]` |
| One shop per PC: a second registration, or a restore at setup after setup, is refused | `DESKTOP.SETUP_ALREADY_DONE` | `RegisterTenantCommandHandler`, `RestoreAtSetupCommandHandler` |
| No password reset by email on the desktop | `DESKTOP.EMAIL_RESET_UNAVAILABLE` | `ForgotPasswordCommandHandler` |
| Wrong recovery key, or the email isn't the active Admin's | `DESKTOP.INVALID_RECOVERY_KEY` | `RecoverPasswordCommandHandler` (via `PasswordResetLookups.FindActiveAdminByEmailAsync`) |
| A file that isn't a PMS backup, a wrong key, or a damaged file (GCM tag fails) | `DESKTOP.BACKUP_INVALID` | `BackupCrypto`, `BackupService` |
| A backup made by a newer version of the app | `DESKTOP.BACKUP_NEWER_VERSION` | `BackupService` (manifest's migration list) |
| `pg_dump` / `pg_restore` failed | `DESKTOP.BACKUP_FAILED` / `DESKTOP.RESTORE_FAILED` | `PostgresTools` |
| The backup name isn't in the folder | `DESKTOP.BACKUP_NOT_FOUND` | `BackupService` |
| The copy folder can't be written | `DESKTOP.BACKUP_FOLDER_UNAVAILABLE` | `BackupService` |
| An uploaded backup over `Desktop:MaxRestoreUploadMegabytes` (4096) | `DESKTOP.BACKUP_TOO_LARGE` | Validator + Kestrel limit |
| Selling, buying or changing data after the trial or after the license expired | `LICENSE.REQUIRED` (403) | `LicenseBehavior` |
| The text isn't a license file (or is cut short) | `LICENSE.INVALID` | `LicenseFile.Check` |
| A license file whose signature isn't the PMS key's: another private key made it (for example a key pair from `keygen` after PMS was built), or it was changed after signing | `LICENSE.WRONG_KEY` | `LicenseFile.Check` (ECDSA P-256, key `PmsLicenseKey.PublicPem`) |
| License made for another PC (fewer than 2 of the 3 hardware parts match) | `LICENSE.OTHER_MACHINE` | `LicenseRules.FitsMachine` |
| License past its end date | `LICENSE.EXPIRED` | `LicenseService` |
| Field lengths: license file 8,000, folder path 1,000, backup name 120 | `VALIDATION.MAX_LENGTH` | Validators (`DesktopLimits`) |

## The license tool

`tools/PMS.LicenseTool` runs on the seller's PC with the PMS private key, which is never in the repository:
- `issue --key <private.pem> --code <PMS1-…> --customer "<shop>" [--expires yyyy-MM-dd] --out <file.lic>` makes the license. With no `--expires` it never expires. It refuses a private key that isn't PMS's (`PmsLicenseKey`) and reads the file back before it reports success.
- `verify --license <file.lic> [--code <PMS1-…>]` checks a file against PMS's own key, or the key given with `--public`.
- `keygen --out <folder> --new-key-pair yes` makes a new pair, and only with that flag. It writes only into `<folder>`, never into the repository, and refuses to overwrite a private key. PMS accepts licenses from the new pair only after `PmsLicenseKey.PublicPem` is changed and PMS is rebuilt and reinstalled.

## Calculations

- **Reading a license:** `LicenseFile.Clean` first drops a byte-order mark, NULs (UTF-16 read as UTF-8), all whitespace and line breaks, and anything outside the outer `{…}`, so a file saved by Notepad, wrapped by email or pasted from a chat still reads. The Settings screen decodes a chosen file as UTF-16 when it starts with a UTF-16 byte-order mark, else as UTF-8.

- **Trial:** `Desktop:TrialDays` (14) from the tenant's `CreatedAt`. If the clock reads earlier than the last time the app saw, the later time counts.
- **Activation code:** `PMS1-` followed by Crockford base32 of a version byte, three 8-byte hashes (Windows' `MachineGuid`, the motherboard's maker and model, the system drive's serial) and a 2-byte checksum, in groups of 5.
- **Backup file:** a plain header (magic, version, salt, nonce prefix), then the zip (manifest, `pg_dump -Fc` database, media) encrypted with AES-256-GCM in 1 MB chunks. The key comes from the recovery key by PBKDF2-SHA256 with 210,000 iterations. The last 14 backups are kept (`Desktop:BackupRetention`).
- **Daily backup:** checked every `Desktop:BackupCheckMinutes` (60). It runs once per business day in the tenant's main time zone (`TimeZones.Today`), the first time it is checked that day.
