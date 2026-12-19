import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { AuthService } from '../../../core/auth/auth.service';
import { ACCOUNT_RULES } from '../../../core/config/app-constants';
import { ErrorMessageService } from '../../../core/i18n/error-message.service';
import { LanguageSwitcherComponent } from '../../../shared/components/language-switcher/language-switcher.component';
import { ParticleCanvasComponent } from '../../../shared/components/particle-canvas/particle-canvas.component';

/** Query parameter the login page reads to say the password was reset. */
export const PASSWORD_RESET_DONE = 'reset';

/**
 * The page the emailed link opens (`/reset-password?token=…`): a new password, twice. On success the
 * user signs in with it; every older session has ended.
 */
@Component({
  selector: 'app-reset-password',
  standalone: true,
  imports: [FormsModule, RouterLink, TranslocoDirective, ParticleCanvasComponent, LanguageSwitcherComponent],
  templateUrl: './reset-password.component.html',
  styleUrls: ['../login/login.component.scss', '../change-password/change-password.component.scss'],
})
export class ResetPasswordComponent {
  private auth = inject(AuthService);
  private router = inject(Router);
  private errors = inject(ErrorMessageService);
  private transloco = inject(TranslocoService);

  readonly rules = ACCOUNT_RULES;
  /** From the link; none means the link was cut short or typed by hand. */
  readonly token = inject(ActivatedRoute).snapshot.queryParamMap.get('token') ?? '';

  newPassword = '';
  confirmPassword = '';
  showPasswords = false;
  saving = signal(false);
  error = signal<string | null>(null);

  save(): void {
    this.error.set(null);
    if (this.newPassword.length < this.rules.minPasswordLength) {
      this.error.set(this.transloco.translate('auth.changePassword.tooShort', { min: this.rules.minPasswordLength }));
      return;
    }
    if (this.newPassword !== this.confirmPassword) {
      this.error.set(this.transloco.translate('auth.changePassword.mismatch'));
      return;
    }
    this.saving.set(true);
    this.auth.resetPassword(this.token, this.newPassword).subscribe({
      next: () => {
        this.saving.set(false);
        this.router.navigate(['/login'], { queryParams: { [PASSWORD_RESET_DONE]: '1' } });
      },
      error: e => { this.saving.set(false); this.error.set(this.errors.message(e)); },
    });
  }
}
