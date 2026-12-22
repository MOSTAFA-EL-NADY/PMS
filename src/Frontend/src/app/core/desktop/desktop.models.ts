/** Mirrors `PMS.SharedKernel/Dtos/DesktopDtos.cs`. Codes are translated (`desktop.license.state.*`, `desktop.backups.kind.*`). */
export type LicenseState = 'notNeeded' | 'licensed' | 'trial' | 'trialEnded' | 'expired';
export type BackupKind = 'automatic' | 'manual' | 'beforeRestore' | 'beforeUpdate';

export interface DesktopStatus {
  edition: 'Web' | 'Desktop';
  setupRequired: boolean;
  appVersion: string;
  licenseState: LicenseState;
  trialEndsAt: string | null;
}

export interface LicenseStatus {
  state: LicenseState;
  activationCode: string;
  customer: string | null;
  licenseId: string | null;
  issuedAt: string | null;
  expiresAt: string | null;
  trialEndsAt: string | null;
  canChangeData: boolean;
}

export interface Backup {
  name: string;
  createdAt: string;
  sizeBytes: number;
  kind: BackupKind;
  appVersion: string;
}

export interface BackupSettings {
  copyFolder: string | null;
  automaticDaily: boolean;
  retention: number;
  lastBackupAt: string | null;
  lastCopyAt: string | null;
  /** An error code when the last copy to the copy folder failed. */
  lastCopyError: string | null;
  backupsFolder: string;
}

/** States in which changes still work (mirrors `LicenseStates.CanChangeData`). */
export const canChangeData = (state: LicenseState): boolean => state === 'notNeeded' || state === 'licensed' || state === 'trial';
