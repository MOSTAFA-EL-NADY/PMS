import { Component, signal, inject } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { FormsModule } from '@angular/forms';
import { LanguageSwitcherComponent } from '../../../shared/components/language-switcher/language-switcher.component';
import { ParticleCanvasComponent } from '../../../shared/components/particle-canvas/particle-canvas.component';
import { AuthService } from '../../../core/auth/auth.service';
import { IS_DESKTOP } from '../../../core/desktop/edition';
import { LanguageService } from '../../../core/i18n/language.service';
import { ErrorMessageService } from '../../../core/i18n/error-message.service';
import { LocaleFormatService } from '../../../core/i18n/locale-format.service';
import {
  ACCOUNT_RULES, DEFAULT_REGISTRATION_CURRENCY, REGISTRATION_CURRENCIES, RegistrationCurrency,
} from '../../../core/config/app-constants';

@Component({
  selector: 'app-register',
  standalone: true,
  imports: [FormsModule, RouterLink, ParticleCanvasComponent, LanguageSwitcherComponent, TranslocoDirective],
  templateUrl: './register.component.html',
  styleUrls: ['../login/login.component.scss', './register.component.scss']
})
export class RegisterComponent {
  private errors = inject(ErrorMessageService);
  private transloco = inject(TranslocoService);
  private language = inject(LanguageService);
  private format = inject(LocaleFormatService);

  organizationName = '';
  fullName = '';
  email = '';
  password = '';
  storeName = '';
  /** The tenant's one currency; it can't be changed after registration. */
  currencyCode: RegistrationCurrency = DEFAULT_REGISTRATION_CURRENCY;
  readonly currencies = REGISTRATION_CURRENCIES;
  showPassword = false;
  readonly minPasswordLength = ACCOUNT_RULES.minPasswordLength;
  /** Desktop edition: this is the PC's one-time setup, not "create another organization". */
  readonly desktop = IS_DESKTOP;

  /** Web edition: the monthly or yearly choice made on the landing page (`?cycle=`), kept on the trial. */
  readonly cycle: 'monthly' | 'yearly' | null = IS_DESKTOP ? null : cycleFrom(inject(ActivatedRoute).snapshot.queryParamMap.get('cycle'));

  loading = signal(false);
  error = signal<string | null>(null);

  constructor(private auth: AuthService, private router: Router) {}

  /** "Egyptian Pound (EGP)" / "جنيه مصري (EGP)" — the name follows the UI language, no per-currency keys. */
  currencyLabel(code: string): string {
    const name = this.format.currencyName(code);
    return name === code ? code : `${name} (${code})`;
  }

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
      currencyCode: this.currencyCode,
      // The language picked on this screen becomes the new admin's saved preference.
      preferredLanguage: this.language.current(),
      billingCycle: this.cycle ?? undefined,
    }).subscribe({
      // Desktop edition: setup done; the owner keeps the recovery key before anything else.
      next: () => { this.loading.set(false); this.router.navigate([this.desktop ? '/setup/recovery-key' : '/dashboard']); },
      error: e => { this.loading.set(false); this.error.set(this.errors.message(e)); },
    });
  }
}

function cycleFrom(value: string | null): 'monthly' | 'yearly' | null {
  return value === 'monthly' || value === 'yearly' ? value : null;
}
