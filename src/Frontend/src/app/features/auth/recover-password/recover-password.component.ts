import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { ACCOUNT_RULES, FIELD_LENGTHS } from '../../../core/config/app-constants';
import { DesktopApi } from '../../../core/desktop/desktop.api';
import { ErrorMessageService } from '../../../core/i18n/error-message.service';
import { LanguageSwitcherComponent } from '../../../shared/components/language-switcher/language-switcher.component';
import { ParticleCanvasComponent } from '../../../shared/components/particle-canvas/particle-canvas.component';
import { PASSWORD_RESET_DONE } from '../reset-password/reset-password.component';

/**
 * Desktop edition, "Forgot password": there's no email on the shop's PC, so the owner proves it is
 * them with the recovery key printed at setup. Staff ask the owner for a temporary password.
 */
@Component({
  selector: 'app-recover-password',
  standalone: true,
  imports: [FormsModule, RouterLink, TranslocoDirective, ParticleCanvasComponent, LanguageSwitcherComponent],
  templateUrl: './recover-password.component.html',
  styleUrls: ['../login/login.component.scss'],
})
export class RecoverPasswordComponent {
  private api = inject(DesktopApi);
  private errors = inject(ErrorMessageService);
  private transloco = inject(TranslocoService);
  private router = inject(Router);

  readonly lengths = FIELD_LENGTHS;
  readonly rules = ACCOUNT_RULES;
  email = '';
  recoveryKey = '';
  password = '';
  confirm = '';
  saving = signal(false);
  error = signal<string | null>(null);

  save(): void {
    if (!this.email.trim() || !this.recoveryKey.trim() || !this.password) {
      this.error.set(this.transloco.translate('desktop.recover.missing'));
      return;
    }
    if (this.password.length < this.rules.minPasswordLength) {
      this.error.set(this.transloco.translate('auth.register.passwordTooShort', { min: this.rules.minPasswordLength }));
      return;
    }
    if (this.password !== this.confirm) {
      this.error.set(this.transloco.translate('desktop.recover.mismatch'));
      return;
    }
    this.saving.set(true);
    this.error.set(null);
    this.api.recoverPassword(this.email.trim(), this.recoveryKey.trim(), this.password).subscribe({
      next: () => { this.saving.set(false); this.router.navigate(['/login'], { queryParams: { [PASSWORD_RESET_DONE]: 1 } }); },
      error: e => { this.saving.set(false); this.error.set(this.errors.message(e)); },
    });
  }
}
