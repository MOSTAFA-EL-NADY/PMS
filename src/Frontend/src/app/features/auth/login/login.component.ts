import { Component, OnInit, signal, inject } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { FormsModule } from '@angular/forms';
import { LanguageSwitcherComponent } from '../../../shared/components/language-switcher/language-switcher.component';
import { ParticleCanvasComponent } from '../../../shared/components/particle-canvas/particle-canvas.component';
import { AuthService } from '../../../core/auth/auth.service';
import { ErrorMessageService } from '../../../core/i18n/error-message.service';
import { SIGN_OUT_REASONS } from '../../../core/auth/auth.interceptor';
import { PASSWORD_RESET_DONE } from '../reset-password/reset-password.component';
import { IS_DESKTOP } from '../../../core/desktop/edition';
import { SHOP_RESTORED } from '../../setup/setup.component';
import { ApiRequestError } from '../../../core/api/api-errors';
import { SubscriptionApi } from '../../../core/subscription/subscription.api';
import { SupportInfo } from '../../../core/subscription/subscription.models';
import { SupportContactComponent } from '../../../shared/components/subscription/support-contact.component';

const TENANT_SUSPENDED = 'AUTH.TENANT_SUSPENDED';

@Component({
  selector: 'app-login',
  standalone: true,
  imports: [FormsModule, RouterLink, ParticleCanvasComponent, LanguageSwitcherComponent, SupportContactComponent, TranslocoDirective],
  templateUrl: './login.component.html',
  styleUrl: './login.component.scss'
})
export class LoginComponent implements OnInit {
  private errors = inject(ErrorMessageService);
  private transloco = inject(TranslocoService);
  private route = inject(ActivatedRoute);
  private subscriptions = inject(SubscriptionApi);

  /** PMS support's details, shown under the "suspended" message (web edition). */
  support = signal<SupportInfo | null>(null);

  email = '';
  password = '';
  showPassword = false;
  readonly year = new Date().getFullYear();

  loading = signal(false);
  error = signal<string | null>(null);

  /** Why the last session ended (disabled, or the password changed), as a translation key. */
  signedOutReason = signal<string | null>(null);
  /** Arrived from a password reset: say the new password is ready. */
  passwordReset = signal(false);
  /** Desktop edition: arrived from restoring the shop from a backup. */
  shopRestored = signal(false);
  /** Desktop edition: no "forgot password" email and no new organizations (one shop per PC). */
  readonly desktop = IS_DESKTOP;

  constructor(private auth: AuthService, private router: Router) {}

  ngOnInit(): void {
    const reason = this.route.snapshot.queryParamMap.get('reason');
    // Only codes the app itself sends here; anything else in the address is ignored.
    if (reason && (SIGN_OUT_REASONS as readonly string[]).includes(reason)) this.signedOutReason.set('errors.' + reason);
    if (reason === TENANT_SUSPENDED) this.loadSupport();
    this.passwordReset.set(this.route.snapshot.queryParamMap.has(PASSWORD_RESET_DONE));
    this.shopRestored.set(this.route.snapshot.queryParamMap.has(SHOP_RESTORED));
  }

  login() {
    if (!this.email || !this.password) {
      this.error.set(this.transloco.translate('auth.login.missingFields'));
      return;
    }
    this.loading.set(true);
    this.error.set(null);
    this.signedOutReason.set(null);
    this.passwordReset.set(false);
    this.auth.login({ email: this.email, password: this.password }).subscribe({
      next: () => { this.loading.set(false); this.router.navigateByUrl(this.auth.landingRoute()); },
      error: e => {
        this.loading.set(false);
        this.error.set(this.errors.message(e));
        if (e instanceof ApiRequestError && e.errors[0]?.code === TENANT_SUSPENDED) this.loadSupport();
      },
    });
  }

  /** A suspended shop is told to contact PMS support: with the ways to reach it. */
  private loadSupport(): void {
    if (this.desktop || this.support()) return;
    this.subscriptions.support().subscribe({ next: s => this.support.set(s), error: () => undefined });
  }
}
