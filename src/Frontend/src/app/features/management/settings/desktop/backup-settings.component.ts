import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { AuthService } from '../../../../core/auth/auth.service';
import { FIELD_LENGTHS, PAGE_SIZES } from '../../../../core/config/app-constants';
import { desktopBridge } from '../../../../core/desktop/desktop-bridge';
import { DesktopApi } from '../../../../core/desktop/desktop.api';
import { Backup, BackupSettings } from '../../../../core/desktop/desktop.models';
import { ErrorMessageService } from '../../../../core/i18n/error-message.service';
import { DialogDirective } from '../../../../shared/directives/dialog.directive';
import { LOCALE_PIPES } from '../../../../shared/pipes/locale-format.pipes';
import { printRecoveryKey } from '../../../setup/print-recovery-key';
import { SHOP_RESTORED } from '../../../setup/setup.component';

const BYTES_PER_MEGABYTE = 1024 * 1024;

/**
 * Settings → Backups (desktop edition): a daily automatic backup of the whole shop, a copy folder
 * (a USB stick), "Back up now", the list of backups with Restore, restoring a file from another PC,
 * and the recovery key that opens them. A restore replaces all data and signs everyone out.
 */
@Component({
  selector: 'app-backup-settings',
  standalone: true,
  imports: [FormsModule, TranslocoDirective, DialogDirective, ...LOCALE_PIPES],
  templateUrl: './backup-settings.component.html',
  styleUrl: './desktop-settings.scss',
})
export class BackupSettingsComponent implements OnInit {
  private api = inject(DesktopApi);
  private auth = inject(AuthService);
  private errors = inject(ErrorMessageService);
  private transloco = inject(TranslocoService);
  private router = inject(Router);

  readonly lengths = FIELD_LENGTHS;
  readonly pageSize = PAGE_SIZES.desktopBackups;
  readonly canChooseFolder = !!desktopBridge();

  settings = signal<BackupSettings | null>(null);
  backups = signal<Backup[]>([]);
  total = signal(0);
  page = signal(1);
  copyFolder = '';
  automaticDaily = true;

  busy = signal(false);
  error = signal<string | null>(null);
  notice = signal<string | null>(null);
  key = signal<string | null>(null);

  /** The backup waiting for "Yes, restore" (or 'file' for an uploaded one). */
  confirming = signal<Backup | 'file' | null>(null);
  file: File | null = null;
  fileKey = '';

  ngOnInit(): void {
    this.api.backupSettings().subscribe({
      next: s => this.applySettings(s),
      error: e => this.error.set(this.errors.message(e)),
    });
    this.loadBackups(1);
  }

  loadBackups(page: number): void {
    this.api.backups(page, this.pageSize).subscribe({
      next: result => { this.backups.set(result.items); this.total.set(result.totalCount); this.page.set(page); },
      error: e => this.error.set(this.errors.message(e)),
    });
  }

  get pages(): number { return Math.max(1, Math.ceil(this.total() / this.pageSize)); }

  megabytes(bytes: number): number { return bytes / BYTES_PER_MEGABYTE; }

  async chooseFolder(): Promise<void> {
    const folder = await desktopBridge()?.chooseFolder();
    if (folder) this.copyFolder = folder;
  }

  saveSettings(): void {
    this.run(this.api.saveBackupSettings(this.copyFolder.trim() || null, this.automaticDaily), s => {
      this.applySettings(s);
      this.notice.set(this.transloco.translate('desktop.backups.saved'));
    });
  }

  backUpNow(): void {
    this.run(this.api.backUpNow(), backup => {
      this.notice.set(this.transloco.translate('desktop.backups.made', { name: backup.name }));
      this.loadBackups(1);
      this.api.backupSettings().subscribe(s => this.applySettings(s));
    });
  }

  showKey(): void {
    this.run(this.api.recoveryKey(), key => this.key.set(key));
  }

  printKey(): void {
    const key = this.key();
    if (key) printRecoveryKey(key, this.auth.user()?.tenantName ?? '');
  }

  pick(event: Event): void {
    this.file = (event.target as HTMLInputElement).files?.[0] ?? null;
  }

  askRestoreFile(): void {
    if (!this.file || !this.fileKey.trim()) {
      this.error.set(this.transloco.translate('setup.restore.missing'));
      return;
    }
    this.confirming.set('file');
  }

  restoreConfirmed(): void {
    const target = this.confirming();
    this.confirming.set(null);
    if (!target) return;
    const call = target === 'file' ? this.api.restoreFile(this.file!, this.fileKey.trim()) : this.api.restore(target.name);
    // Everyone signs in again: the restored data has its own users and sessions.
    this.run(call, () => {
      this.auth.logout();
      this.router.navigate(['/login'], { queryParams: { [SHOP_RESTORED]: 1 } });
    });
  }

  private applySettings(s: BackupSettings): void {
    this.settings.set(s);
    this.copyFolder = s.copyFolder ?? '';
    this.automaticDaily = s.automaticDaily;
  }

  private run<T>(call: import('rxjs').Observable<T>, done: (value: T) => void): void {
    this.busy.set(true);
    this.error.set(null);
    this.notice.set(null);
    call.subscribe({
      next: value => { this.busy.set(false); done(value); },
      error: e => { this.busy.set(false); this.error.set(this.errors.message(e)); },
    });
  }
}
