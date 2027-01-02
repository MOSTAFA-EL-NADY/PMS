import { Component, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { TranslocoDirective } from '@jsverse/transloco';
import { AuthService } from '../../core/auth/auth.service';
import { SubscriptionApi } from '../../core/subscription/subscription.api';
import { MySubscription } from '../../core/subscription/subscription.models';
import { ErrorMessageService } from '../../core/i18n/error-message.service';
import { LanguageSwitcherComponent } from '../../shared/components/language-switcher/language-switcher.component';
import { ParticleCanvasComponent } from '../../shared/components/particle-canvas/particle-canvas.component';
import { LoadErrorComponent } from '../../shared/components/load-error/load-error.component';
import { SubscriptionSummaryComponent } from '../../shared/components/subscription/subscription-summary.component';

/**
 * The renewal and support page (web edition): once a shop's subscription has expired, the only
 * page that opens. It says when it ended, how to pay (for the owner) or to ask the owner (for
 * everyone else), and how to reach PMS support. When the admin has renewed it, "Check again" opens
 * the shop without signing out.
 */
@Component({
  selector: 'app-renew',
  standalone: true,
  imports: [TranslocoDirective, LanguageSwitcherComponent, ParticleCanvasComponent, LoadErrorComponent, SubscriptionSummaryComponent],
  template: `
    <app-particle-canvas />
    <div class="auth-lang"><app-language-switcher /></div>
    <main class="page-wrapper" *transloco="let t">
      <div class="renew-card card">
        <h1 class="heading">{{ t('subscription.renew.title') }}</h1>
        <p class="subheading">{{ canPay ? t('subscription.renew.leadOwner') : t('subscription.renew.leadStaff') }}</p>
        @if (error(); as message) {
          <app-load-error [message]="message" (retry)="load()" />
        } @else if (data(); as d) {
          <app-subscription-summary [preloaded]="d" />
        } @else {
          <p role="status">{{ t('common.loading') }}</p>
        }
        @if (stillExpired()) { <p class="still" role="status">{{ t('subscription.renew.stillExpired') }}</p> }
        <div class="actions">
          <button type="button" class="btn-primary" (click)="checkAgain()" [disabled]="checking()" data-testid="check-again">
            {{ checking() ? t('common.loading') : t('subscription.renew.checkAgain') }}
          </button>
          <button type="button" class="btn-ghost" (click)="signOut()">{{ t('nav.logout') }}</button>
        </div>
      </div>
    </main>
  `,
  styles: [`
    .auth-lang { position: fixed; z-index: 3; top: 16px; inset-inline-end: 16px; }
    .page-wrapper { position: relative; z-index: 2; min-height: 100vh; display: grid; place-items: center; padding: 24px; }
    .renew-card { width: min(560px, 100%); display: grid; gap: 16px; padding: 28px; }
    .heading { font-size: 24px; margin: 0; }
    .subheading { color: var(--text-secondary); margin: 0; }
    .actions { display: flex; gap: 12px; flex-wrap: wrap; }
    .still { color: var(--color-warning); margin: 0; }
  `]
})
export class RenewComponent {
  private api = inject(SubscriptionApi);
  private auth = inject(AuthService);
  private router = inject(Router);
  private errors = inject(ErrorMessageService);

  readonly canPay = this.auth.can('settings.manage');
  readonly data = signal<MySubscription | null>(null);
  readonly error = signal<string | null>(null);
  readonly checking = signal(false);
  readonly stillExpired = signal(false);

  constructor() { this.load(); }

  load(): void {
    this.error.set(null);
    this.api.mine().subscribe({ next: d => this.data.set(d), error: e => this.error.set(this.errors.message(e)) });
  }

  /** The admin may have renewed it meanwhile: reload the user, and open the shop if it is. */
  checkAgain(): void {
    this.checking.set(true);
    this.stillExpired.set(false);
    this.auth.refresh().subscribe({
      next: () => {
        this.checking.set(false);
        if (this.auth.subscriptionExpired()) { this.stillExpired.set(true); this.load(); }
        else this.router.navigateByUrl(this.auth.landingRoute());
      },
      error: e => { this.checking.set(false); this.error.set(this.errors.message(e)); },
    });
  }

  signOut(): void {
    this.auth.logout();
    this.router.navigateByUrl('/login');
  }
}
