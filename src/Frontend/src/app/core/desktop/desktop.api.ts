import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, map } from 'rxjs';
import { environment } from '../../../environments/environment';
import { ApiService } from '../api/api.service';
import { PagedResult } from '../models/catalog.models';
import { Backup, BackupSettings, DesktopStatus, LicenseStatus } from './desktop.models';

/** Form field names of a restore upload (`DesktopController.BackupField` / `RecoveryKeyField`). */
const BACKUP_FIELD = 'backup';
const RECOVERY_KEY_FIELD = 'recoveryKey';

/** The desktop edition's endpoints (`/api/desktop/*`, `DesktopController`). */
@Injectable({ providedIn: 'root' })
export class DesktopApi {
  private api = inject(ApiService);
  private http = inject(HttpClient);

  status(): Observable<DesktopStatus> {
    return this.api.get<DesktopStatus>('desktop/status');
  }

  recoveryKey(): Observable<string> {
    return this.api.get<{ key: string }>('desktop/recovery-key').pipe(map(r => r.key));
  }

  recoverPassword(email: string, recoveryKey: string, newPassword: string): Observable<boolean> {
    return this.api.post<boolean>('desktop/recover-password', { email, recoveryKey, newPassword });
  }

  backups(page: number, pageSize: number): Observable<PagedResult<Backup>> {
    return this.api.get<PagedResult<Backup>>('desktop/backups', { page, pageSize });
  }

  backUpNow(): Observable<Backup> {
    return this.api.post<Backup>('desktop/backups', {});
  }

  restore(name: string): Observable<boolean> {
    return this.api.post<boolean>(`desktop/backups/${encodeURIComponent(name)}/restore`, {});
  }

  restoreFile(file: File, recoveryKey: string): Observable<boolean> {
    return this.api.post<boolean>('desktop/backups/restore', this.upload(file, recoveryKey));
  }

  /** First-run setup on a new PC: no one is signed in yet. */
  restoreAtSetup(file: File, recoveryKey: string): Observable<boolean> {
    return this.api.post<boolean>('desktop/setup/restore', this.upload(file, recoveryKey));
  }

  backupSettings(): Observable<BackupSettings> {
    return this.api.get<BackupSettings>('desktop/backup-settings');
  }

  saveBackupSettings(copyFolder: string | null, automaticDaily: boolean): Observable<BackupSettings> {
    return this.api.put<BackupSettings>('desktop/backup-settings', { copyFolder, automaticDaily });
  }

  license(): Observable<LicenseStatus> {
    return this.api.get<LicenseStatus>('desktop/license');
  }

  activateLicense(license: string): Observable<LicenseStatus> {
    return this.api.post<LicenseStatus>('desktop/license', { license });
  }

  /** The support logs zip, as a file to save. */
  exportLogs(): Observable<Blob> {
    return this.http.get(`${environment.apiBaseUrl}/desktop/logs/export`, { responseType: 'blob' });
  }

  private upload(file: File, recoveryKey: string): FormData {
    const form = new FormData();
    form.append(BACKUP_FIELD, file, file.name);
    form.append(RECOVERY_KEY_FIELD, recoveryKey);
    return form;
  }
}
