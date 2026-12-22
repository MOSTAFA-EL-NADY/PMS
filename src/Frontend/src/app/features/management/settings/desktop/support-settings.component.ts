import { Component, OnInit, inject, signal } from '@angular/core';
import { TranslocoDirective } from '@jsverse/transloco';
import { DesktopApi } from '../../../../core/desktop/desktop.api';
import { DesktopStatusService } from '../../../../core/desktop/desktop-status.service';
import { ErrorMessageService } from '../../../../core/i18n/error-message.service';

/**
 * Settings → Support (desktop edition): the version, and the logs as a zip to send to support by
 * hand. Nothing is sent anywhere by the app (owner's decision); the logs hold no passwords or phones.
 */
@Component({
  selector: 'app-support-settings',
  standalone: true,
  imports: [TranslocoDirective],
  templateUrl: './support-settings.component.html',
  styleUrl: './desktop-settings.scss',
})
export class SupportSettingsComponent implements OnInit {
  private api = inject(DesktopApi);
  private errors = inject(ErrorMessageService);
  readonly desktop = inject(DesktopStatusService);
  busy = signal(false);
  error = signal<string | null>(null);

  ngOnInit(): void {
    if (!this.desktop.status()) this.desktop.load().subscribe();
  }

  exportLogs(): void {
    this.busy.set(true);
    this.error.set(null);
    this.api.exportLogs().subscribe({
      next: blob => {
        this.busy.set(false);
        const url = URL.createObjectURL(blob);
        const link = document.createElement('a');
        link.href = url;
        link.download = 'pms-logs.zip';
        link.click();
        setTimeout(() => URL.revokeObjectURL(url));
      },
      error: e => { this.busy.set(false); this.error.set(this.errors.message(e)); },
    });
  }
}
