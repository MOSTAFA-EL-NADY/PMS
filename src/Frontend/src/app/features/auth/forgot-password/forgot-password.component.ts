import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { AuthService } from '../../../core/auth/auth.service';
import { FIELD_LENGTHS } from '../../../core/config/app-constants';
import { ErrorMessageService } from '../../../core/i18n/error-message.service';
import { LanguageSwitcherComponent } from '../../../shared/components/language-switcher/language-switcher.component';
import { ParticleCanvasComponent } from '../../../shared/components/particle-canvas/particle-canvas.component';

/**
 * "Forgot password": asks for the email and says a link is on its way. The API answers the same
 * whether or not the email has an account, so this page does too.
 */
@Component({
  selector: 'app-forgot-password',
  standalone: true,
  imports: [FormsModule, RouterLink, TranslocoDirective, ParticleCanvasComponent, LanguageSwitcherComponent],
  templateUrl: './forgot-password.component.html',
  styleUrls: ['../login/login.component.scss', './forgot-password.component.scss'],
})
export class ForgotPasswordComponent {
  private auth = inject(AuthService);
  private errors = inject(ErrorMessageService);
  private transloco = inject(TranslocoService);

  readonly lengths = FIELD_LENGTHS;
  email = '';
  sending = signal(false);
  /** The address the link was sent to (shown in the confirmation). */
  sentTo = signal<string | null>(null);
  error = signal<string | null>(null);

  send(): void {
    const email = this.email.trim();
    if (!email) {
      this.error.set(this.transloco.translate('auth.forgot.emailRequired'));
      return;
    }
    this.sending.set(true);
    this.error.set(null);
    this.auth.forgotPassword(email).subscribe({
      next: () => { this.sending.set(false); this.sentTo.set(email); },
      error: e => { this.sending.set(false); this.error.set(this.errors.message(e)); },
    });
  }

  /** "Use another email": back to the form. */
  again(): void {
    this.sentTo.set(null);
  }
}
