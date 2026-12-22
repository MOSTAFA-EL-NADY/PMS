import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { FIELD_LENGTHS } from '../../../../core/config/app-constants';
import { DesktopApi } from '../../../../core/desktop/desktop.api';
import { DesktopStatusService } from '../../../../core/desktop/desktop-status.service';
import { LicenseStatus } from '../../../../core/desktop/desktop.models';
import { ErrorMessageService } from '../../../../core/i18n/error-message.service';
import { LOCALE_PIPES } from '../../../../shared/pipes/locale-format.pipes';

/**
 * Settings → License (desktop edition): whether this PC is licensed or on trial, the activation
 * code to send the seller, and where to paste (or open) the license file they send back.
 */
@Component({
  selector: 'app-license-settings',
  standalone: true,
  imports: [FormsModule, TranslocoDirective, ...LOCALE_PIPES],
  templateUrl: './license-settings.component.html',
  styleUrl: './desktop-settings.scss',
})
export class LicenseSettingsComponent implements OnInit {
  private api = inject(DesktopApi);
  private desktop = inject(DesktopStatusService);
  private errors = inject(ErrorMessageService);
  private transloco = inject(TranslocoService);

  readonly lengths = FIELD_LENGTHS;
  status = signal<LicenseStatus | null>(null);
  license = '';
  busy = signal(false);
  error = signal<string | null>(null);
  saved = signal(false);
  copied = signal(false);

  ngOnInit(): void {
    this.api.license().subscribe({
      next: s => this.status.set(s),
      error: e => this.error.set(this.errors.message(e)),
    });
  }

  tone(state: string): 'ok' | 'warn' | 'bad' {
    return state === 'licensed' ? 'ok' : state === 'trial' ? 'warn' : 'bad';
  }

  copyCode(): void {
    const code = this.status()?.activationCode;
    if (code) void navigator.clipboard?.writeText(code).then(() => this.copied.set(true), () => undefined);
  }

  async openFile(event: Event): Promise<void> {
    const file = (event.target as HTMLInputElement).files?.[0];
    if (file) this.license = readLicenseText(await file.arrayBuffer());
  }

  activate(): void {
    if (!this.license.trim()) {
      this.error.set(this.transloco.translate('desktop.license.missing'));
      return;
    }
    this.busy.set(true);
    this.error.set(null);
    this.saved.set(false);
    this.api.activateLicense(this.license.trim()).subscribe({
      next: s => {
        this.busy.set(false);
        this.status.set(s);
        this.saved.set(true);
        this.license = '';
        this.desktop.load().subscribe();
      },
      error: e => { this.busy.set(false); this.error.set(this.errors.message(e)); },
    });
  }
}

/**
 * A license file's text in whatever encoding an editor saved it in: UTF-16 (Notepad's "Unicode",
 * or PowerShell's `>`) by its byte-order mark, else UTF-8. The server cleans what's left.
 */
export function readLicenseText(buffer: ArrayBuffer): string {
  const bytes = new Uint8Array(buffer);
  const encoding = bytes[0] === 0xff && bytes[1] === 0xfe ? 'utf-16le'
    : bytes[0] === 0xfe && bytes[1] === 0xff ? 'utf-16be'
      : 'utf-8';
  return new TextDecoder(encoding).decode(bytes).trim();
}
