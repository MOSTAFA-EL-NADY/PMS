import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { DesktopApi } from '../../core/desktop/desktop.api';
import { ErrorMessageService } from '../../core/i18n/error-message.service';
import { FIELD_LENGTHS } from '../../core/config/app-constants';
import { LanguageSwitcherComponent } from '../../shared/components/language-switcher/language-switcher.component';
import { ParticleCanvasComponent } from '../../shared/components/particle-canvas/particle-canvas.component';

/** Query parameter the sign-in page reads to say the shop came back from a backup. */
export const SHOP_RESTORED = 'restored';

/**
 * Desktop edition, first run on this PC: start a new shop (the registration form) or bring an
 * existing shop back from a backup file and the recovery key printed when it was set up.
 */
@Component({
  selector: 'app-setup',
  standalone: true,
  imports: [FormsModule, RouterLink, TranslocoDirective, ParticleCanvasComponent, LanguageSwitcherComponent],
  templateUrl: './setup.component.html',
  styleUrls: ['../auth/login/login.component.scss', './setup.component.scss'],
})
export class SetupComponent {
  private api = inject(DesktopApi);
  private errors = inject(ErrorMessageService);
  private transloco = inject(TranslocoService);
  private router = inject(Router);

  readonly lengths = FIELD_LENGTHS;
  /** `choose`: the two ways in; `restore`: the backup form. */
  mode = signal<'choose' | 'restore'>('choose');
  file: File | null = null;
  recoveryKey = '';
  restoring = signal(false);
  error = signal<string | null>(null);

  pick(event: Event): void {
    this.file = (event.target as HTMLInputElement).files?.[0] ?? null;
  }

  restore(): void {
    if (!this.file || !this.recoveryKey.trim()) {
      this.error.set(this.transloco.translate('setup.restore.missing'));
      return;
    }
    this.restoring.set(true);
    this.error.set(null);
    this.api.restoreAtSetup(this.file, this.recoveryKey.trim()).subscribe({
      next: () => { this.restoring.set(false); this.router.navigate(['/login'], { queryParams: { [SHOP_RESTORED]: 1 } }); },
      error: e => { this.restoring.set(false); this.error.set(this.errors.message(e)); },
    });
  }
}
