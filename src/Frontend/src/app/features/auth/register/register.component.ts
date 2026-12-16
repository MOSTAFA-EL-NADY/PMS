import { Component, signal, inject } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { FormsModule } from '@angular/forms';
import { LanguageSwitcherComponent } from '../../../shared/components/language-switcher/language-switcher.component';
import { ParticleCanvasComponent } from '../../../shared/components/particle-canvas/particle-canvas.component';
import { AuthService } from '../../../core/auth/auth.service';
import { LanguageService } from '../../../core/i18n/language.service';
import { ErrorMessageService } from '../../../core/i18n/error-message.service';
import { ACCOUNT_RULES } from '../../../core/config/app-constants';

@Component({
  selector: 'app-register',
  standalone: true,
  imports: [FormsModule, RouterLink, ParticleCanvasComponent, LanguageSwitcherComponent, TranslocoDirective],
  templateUrl: './register.component.html',
  styleUrl: '../login/login.component.scss'
})
export class RegisterComponent {
  private errors = inject(ErrorMessageService);
  private transloco = inject(TranslocoService);
  private language = inject(LanguageService);

  organizationName = '';
  fullName = '';
  email = '';
  password = '';
  storeName = '';
  showPassword = false;
  readonly minPasswordLength = ACCOUNT_RULES.minPasswordLength;

  loading = signal(false);
  error = signal<string | null>(null);

  constructor(private auth: AuthService, private router: Router) {}

  register() {
    if (!this.organizationName || !this.email || !this.password) {
      this.error.set(this.transloco.translate('auth.register.missingFields'));
      return;
    }
    if (this.password.length < this.minPasswordLength) {
      this.error.set(this.transloco.translate('auth.register.passwordTooShort', { min: this.minPasswordLength }));
      return;
    }
    this.loading.set(true);
    this.error.set(null);
    this.auth.register({
      organizationName: this.organizationName,
      fullName: this.fullName || undefined,
      email: this.email,
      password: this.password,
      // Default the first store name in the admin's language rather than the API's English fallback.
      storeName: this.storeName.trim() || this.transloco.translate('auth.register.storePlaceholder'),
      currencyCode: 'USD',
      // The language picked on this screen becomes the new admin's saved preference.
      preferredLanguage: this.language.current(),
    }).subscribe({
      next: () => { this.loading.set(false); this.router.navigate(['/dashboard']); },
      error: e => { this.loading.set(false); this.error.set(this.errors.message(e)); },
    });
  }
}
