import { Component, computed, inject, input, signal } from '@angular/core';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { SubscriptionApi } from '../../../core/subscription/subscription.api';
import { MySubscription } from '../../../core/subscription/subscription.models';
import { ErrorMessageService } from '../../../core/i18n/error-message.service';
import { LocaleFormatService } from '../../../core/i18n/locale-format.service';
import { LOCALE_PIPES } from '../../pipes/locale-format.pipes';
import { LoadErrorComponent } from '../load-error/load-error.component';
import { SupportContactComponent } from './support-contact.component';
import { SubscriptionPaymentsComponent } from './subscription-payments.component';

/**
 * The shop's subscription: where it stands and until when, its plan and prices, how to pay (for the
 * owner: the platform's InstaPay and Vodafone Cash accounts) and PMS support. Settings → Subscription
 * and the renewal page both show it. The owner reports a transfer with the form below the accounts
 * (`app-subscription-payments`); PMS confirms it and the period moves on.
 */
@Component({
  selector: 'app-subscription-summary',
  standalone: true,
  imports: [TranslocoDirective, LoadErrorComponent, SupportContactComponent, SubscriptionPaymentsComponent, ...LOCALE_PIPES],
  template: `
    <div class="summary" *transloco="let t" data-testid="subscription-summary">
      @if (error(); as message) {
        <app-load-error [message]="message" (retry)="load()" />
      } @else if (data(); as d) {
        <section class="block" aria-labelledby="sub-status">
          <h3 id="sub-status" class="block-title">{{ t('subscription.status.title') }}</h3>
          <p class="state">
            <span class="badge" [class.badge-success]="d.status.state === 'active' || d.status.state === 'trial'"
                  [class.badge-warning]="d.status.state === 'grace'" [class.badge-error]="d.status.state === 'expired'"
                  data-testid="subscription-state">
              <span class="badge-dot"></span>{{ t('subscription.state.' + d.status.state) }}
            </span>
            @if (d.status.cycle && d.status.cycle !== 'none') { <span class="cycle">{{ t('subscription.cycle.' + d.status.cycle) }}</span> }
          </p>
          <p class="when">{{ whenLine(d) }}</p>
        </section>

        @if (d.plan; as p) {
          <section class="block" aria-labelledby="sub-plan">
            <h3 id="sub-plan" class="block-title">{{ t('subscription.plan.title') }}</h3>
            <p class="plan-name data">{{ lang() === 'ar' ? p.nameAr : p.nameEn }}</p>
            @if (p.priceMonthly != null || p.priceYearly != null) {
              <ul class="prices">
                @if (p.priceMonthly != null) { <li>{{ t('subscription.plan.monthly', { price: (p.priceMonthly | money: p.currencyCode) }) }}</li> }
                @if (p.priceYearly != null) {
                  <li>{{ t('subscription.plan.yearly', { price: (p.priceYearly | money: p.currencyCode) }) }}
                    @if (p.yearlySavingPercent) { <span class="saving">{{ t('subscription.plan.saving', { percent: (p.yearlySavingPercent | appPercent) }) }}</span> }
                  </li>
                }
              </ul>
            } @else {
              <p class="muted">{{ t('subscription.plan.noPrice') }}</p>
            }
          </section>
        }

        <section class="block" aria-labelledby="sub-pay">
          <h3 id="sub-pay" class="block-title">{{ t('subscription.pay.title') }}</h3>
          @if (d.paymentAccounts; as a) {
            @if (a.instaPay || a.vodafoneCash) {
              <ul class="accounts">
                @if (a.instaPay) { <li><span class="label">{{ t('subscription.method.instapay') }}</span> <bdi class="data" dir="ltr">{{ a.instaPay }}</bdi></li> }
                @if (a.vodafoneCash) { <li><span class="label">{{ t('subscription.method.vodafoneCash') }}</span> <bdi class="data" dir="ltr">{{ a.vodafoneCash }}</bdi></li> }
                @if (a.accountName) { <li><span class="label">{{ t('subscription.pay.accountName') }}</span> <bdi class="data">{{ a.accountName }}</bdi></li> }
              </ul>
              <p class="muted">{{ t('subscription.pay.howTo') }}</p>
            } @else {
              <p class="muted">{{ t('subscription.pay.noAccounts') }}</p>
            }
            <app-subscription-payments [subscription]="d" />
          } @else {
            <p class="muted" data-testid="ask-owner">{{ t('subscription.pay.askOwner') }}</p>
          }
        </section>

        <section class="block" aria-labelledby="sub-support">
          <h3 id="sub-support" class="block-title">{{ t('subscription.support.title') }}</h3>
          <app-support-contact [info]="d.support" />
        </section>
      } @else {
        <p class="muted" role="status">{{ t('common.loading') }}</p>
      }
    </div>
  `,
  styles: [`
    .summary { display: grid; gap: 20px; }
    .block-title { font-size: 14px; font-weight: 600; margin: 0 0 8px; color: var(--text-secondary); }
    .state { display: flex; gap: 10px; align-items: center; flex-wrap: wrap; margin: 0 0 6px; }
    .cycle { color: var(--text-secondary); }
    .when { margin: 0; }
    .plan-name { font-size: 16px; font-weight: 600; margin: 0 0 6px; }
    .prices, .accounts { list-style: none; margin: 0 0 8px; padding: 0; display: grid; gap: 6px; }
    .saving { margin-inline-start: 8px; color: var(--color-success); font-weight: 600; }
    .label { color: var(--text-secondary); margin-inline-end: 6px; }
    .muted { color: var(--text-secondary); margin: 0; }
  `]
})
export class SubscriptionSummaryComponent {
  private api = inject(SubscriptionApi);
  private errors = inject(ErrorMessageService);
  private transloco = inject(TranslocoService);
  private format = inject(LocaleFormatService);

  /** Filled by a parent that already loaded it (the renewal page); otherwise loaded here. */
  readonly preloaded = input<MySubscription | null>(null);
  private loaded = signal<MySubscription | null>(null);
  readonly data = computed(() => this.preloaded() ?? this.loaded());
  readonly error = signal<string | null>(null);
  readonly lang = signal(this.transloco.getActiveLang());

  constructor() {
    this.transloco.langChanges$.subscribe(l => this.lang.set(l));
    queueMicrotask(() => { if (!this.preloaded()) this.load(); });
  }

  load(): void {
    this.error.set(null);
    this.api.mine().subscribe({
      next: d => this.loaded.set(d),
      error: e => this.error.set(this.errors.message(e)),
    });
  }

  /** "Free trial until …", "Paid until …", "Ended on … (grace until …)", "No end date". */
  whenLine(d: MySubscription): string {
    const s = d.status;
    if (!s.endsAt) return this.transloco.translate('subscription.when.noEnd');
    const key = 'subscription.when.' + s.state;
    return this.transloco.translate(key, { date: this.date(s.endsAt), grace: s.graceEndsAt ? this.date(s.graceEndsAt) : '', days: s.daysLeft });
  }

  private date(iso: string): string {
    return this.format.date(iso, 'date');
  }
}
