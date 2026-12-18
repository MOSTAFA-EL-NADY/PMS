import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { AuthService } from '../../../core/auth/auth.service';
import { ACCOUNT_RULES } from '../../../core/config/app-constants';
import { ErrorMessageService } from '../../../core/i18n/error-message.service';
import { LanguageSwitcherComponent } from '../../../shared/components/language-switcher/language-switcher.component';
import { ParticleCanvasComponent } from '../../../shared/components/particle-canvas/particle-canvas.component';

/**
 * The signed-in user changes their own password. With a temporary password (a new user, or one a
 * manager reset) this is the only page open until it's done.
 */
@Component({
  selector: 'app-change-password',
  standalone: true,
  imports: [FormsModule, TranslocoDirective, ParticleCanvasComponent, LanguageSwitcherComponent],
  templateUrl: './change-password.component.html',
  styleUrls: ['../login/login.component.scss', './change-password.component.scss'],
})
export class ChangePasswordComponent {
  private auth = inject(AuthService);
  private router = inject(Router);
  private errors = inject(ErrorMessageService);
  private transloco = inject(TranslocoService);

  readonly rules = ACCOUNT_RULES;
  readonly temporary = this.auth.mustChangePassword;
  readonly userName = computed(() => this.auth.user()?.username ?? '');

  currentPassword = '';
  newPassword = '';
  confirmPassword = '';
  showPasswords = false;

  saving = signal(false);
  error = signal<string | null>(null);

  save(): void {
    this.error.set(null);
    const problem = !this.currentPassword || !this.newPassword
      ? 'missingFields'
      : this.newPassword.length < this.rules.minPasswordLength
        ? 'tooShort'
        : this.newPassword !== this.confirmPassword ? 'mismatch' : null;
    if (problem) {
      this.error.set(this.transloco.translate('auth.changePassword.' + problem, { min: this.rules.minPasswordLength }));
      return;
    }

    this.saving.set(true);
    this.auth.changePassword({ currentPassword: this.currentPassword, newPassword: this.newPassword }).subscribe({
      next: () => { this.saving.set(false); this.router.navigateByUrl(this.auth.landingRoute()); },
      error: e => { this.saving.set(false); this.error.set(this.errors.message(e)); },
    });
  }

  back(): void { this.router.navigateByUrl(this.auth.landingRoute()); }

  signOut(): void {
    this.auth.logout();
    this.router.navigate(['/login']);
  }
}
