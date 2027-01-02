import { Component, computed, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective } from '@jsverse/transloco';
import { FIELD_LENGTHS, PAGE_SIZES } from '../../../core/config/app-constants';
import { ErrorMessageService } from '../../../core/i18n/error-message.service';
import { SubscriptionApi } from '../../../core/subscription/subscription.api';
import {
  MySubscription, PaidCycle, SubscriptionPayment, SubscriptionPaymentMethod,
} from '../../../core/subscription/subscription.models';
import { PagedResult } from '../../../core/models/catalog.models';
import { ReportPagerComponent } from '../../../features/reports/report-pager.component';
import { LOCALE_PIPES } from '../../pipes/locale-format.pipes';
import { uuidv7 } from '../../utils/uuid';
import { LoadErrorComponent } from '../load-error/load-error.component';

/**
 * The owner's side of paying PMS (web edition): the "I sent the money" form (InstaPay or Vodafone
 * Cash, the cycle, the amount, the transfer's reference and the number it came from), the payment
 * that waits for PMS to check it, and the payments sent before. One payment waits at a time; the
 * server refuses a second, and a reference any shop has used. Shown by the subscription summary to
 * users who may manage settings.
 */
@Component({
  selector: 'app-subscription-payments',
  standalone: true,
  imports: [TranslocoDirective, FormsModule, LoadErrorComponent, ReportPagerComponent, ...LOCALE_PIPES],
  template: `
    <div class="payments" *transloco="let t" data-testid="subscription-payments">
      @if (loadError(); as message) {
        <app-load-error [message]="message" (retry)="load(page())" />
      } @else if (list(); as l) {
        @if (pending(); as p) {
          <div class="pending card-lite" role="status" data-testid="payment-pending">
            <span class="badge badge-warning"><span class="badge-dot"></span>{{ t('subscription.payments.status.pending') }}</span>
            <p>{{ t('subscription.payments.pendingLine', { amount: (p.amount | money: p.currencyCode), method: t('subscription.method.' + p.method), date: (p.reportedAt | appDate: 'dateTime') }) }}</p>
          </div>
        } @else if (canReport()) {
          @if (!formOpen()) {
            @if (justSent()) { <p class="sent" role="status">{{ t('subscription.payments.sent') }}</p> }
            <button type="button" class="btn-primary" (click)="openForm()" data-testid="open-payment-form">{{ t('subscription.payments.open') }}</button>
          } @else {
            <form class="pay-form" novalidate (ngSubmit)="submit()" aria-labelledby="pay-form-title" data-testid="payment-form">
              <h4 id="pay-form-title" class="form-title">{{ t('subscription.payments.formTitle') }}</h4>
              <fieldset class="form-group methods">
                <legend class="form-label">{{ t('subscription.payments.method') }}</legend>
                @for (m of methods(); track m) {
                  <label class="choice">
                    <input type="radio" name="method" [value]="m" [(ngModel)]="method" />
                    {{ t('subscription.method.' + m) }}
                  </label>
                }
              </fieldset>
              <div class="form-row">
                <div class="form-group">
                  <label class="form-label" for="pay-cycle">{{ t('subscription.payments.cycle') }}</label>
                  <select id="pay-cycle" class="form-select" name="cycle" [(ngModel)]="cycle" (ngModelChange)="onCycle($event)">
                    @for (c of cycles(); track c) { <option [value]="c">{{ t('subscription.cycle.' + c) }}</option> }
                  </select>
                </div>
                <div class="form-group">
                  <label class="form-label" for="pay-amount">{{ t('subscription.payments.amount', { currency: currency() }) }}</label>
                  <input id="pay-amount" class="form-input" name="amount" type="number" inputmode="decimal" min="0" step="any"
                         [(ngModel)]="amount" [attr.aria-invalid]="tried() && !amountValid()" />
                  @if (tried() && !amountValid()) { <span class="error-msg">{{ t('subscription.payments.amountRequired') }}</span> }
                </div>
              </div>
              <div class="form-group">
                <label class="form-label" for="pay-reference">{{ t('subscription.payments.reference') }}</label>
                <input id="pay-reference" class="form-input" name="reference" dir="auto" autocomplete="off"
                       [maxlength]="maxReference" [(ngModel)]="reference" [attr.aria-invalid]="tried() && !reference.trim()"
                       aria-describedby="pay-reference-hint" />
                <span id="pay-reference-hint" class="hint">{{ t('subscription.payments.referenceHint') }}</span>
                @if (tried() && !reference.trim()) { <span class="error-msg">{{ t('subscription.payments.referenceRequired') }}</span> }
              </div>
              <div class="form-group">
                <label class="form-label" for="pay-payer">{{ t('subscription.payments.payer') }}</label>
                <input id="pay-payer" class="form-input" name="payer" dir="auto" inputmode="tel" autocomplete="tel"
                       [maxlength]="maxPhone" [(ngModel)]="payer" [attr.aria-invalid]="tried() && !payer.trim()" />
                @if (tried() && !payer.trim()) { <span class="error-msg">{{ t('subscription.payments.payerRequired') }}</span> }
              </div>
              @if (submitError(); as message) { <p class="error-msg" role="alert">{{ message }}</p> }
              <div class="form-actions">
                <button type="submit" class="btn-primary" [disabled]="sending()" data-testid="send-payment">
                  {{ sending() ? t('subscription.payments.sending') : t('subscription.payments.submit') }}
                </button>
                <button type="button" class="btn-ghost" (click)="formOpen.set(false)">{{ t('common.cancel') }}</button>
              </div>
            </form>
          }
        }

        <h4 class="form-title">{{ t('subscription.payments.title') }}</h4>
        @if (l.items.length === 0) {
          <p class="muted">{{ t('subscription.payments.empty') }}</p>
        } @else {
          <ul class="history" data-testid="payment-history">
            @for (p of l.items; track p.id) {
              <li class="row">
                <div class="row-top">
                  <span class="amount">{{ p.amount | money: p.currencyCode }}</span>
                  <span class="badge" [class.badge-success]="p.status === 'confirmed'" [class.badge-warning]="p.status === 'pending'"
                        [class.badge-error]="p.status === 'rejected'" data-testid="payment-status">
                    <span class="badge-dot"></span>{{ t('subscription.payments.status.' + p.status) }}
                  </span>
                </div>
                <div class="row-meta">
                  <span>{{ t('subscription.method.' + p.method) }}</span>
                  <span>{{ t('subscription.cycle.' + p.cycle) }}</span>
                  <span>{{ p.reportedAt | appDate: 'date' }}</span>
                  <span>{{ t('subscription.payments.referenceShort') }} <bdi class="data" dir="auto">{{ p.reference }}</bdi></span>
                  @if (p.recordedByPms) { <span>{{ t('subscription.payments.recordedByPms') }}</span> }
                </div>
                @if (p.status === 'confirmed' && p.periodTo) {
                  <p class="note">{{ t('subscription.payments.paidUntil', { date: (p.periodTo | appDate: 'date') }) }}</p>
                }
                @if (p.status === 'rejected') {
                  <p class="note rejected">{{ t('subscription.payments.rejectedBecause') }} <bdi class="data">{{ p.rejectReason }}</bdi></p>
                }
              </li>
            }
          </ul>
          @if (pageCount() > 1) {
            <app-report-pager [page]="page()" [pageCount]="pageCount()" [total]="l.totalCount" (pageChange)="load($event)" />
          }
        }
      } @else {
        <p class="muted" role="status">{{ t('common.loading') }}</p>
      }
    </div>
  `,
  styles: [`
    .payments { display: grid; gap: 12px; }
    .card-lite { background: rgba(255, 255, 255, 0.03); border: 1px solid var(--border-subtle, rgba(255,255,255,0.08)); border-radius: 10px; padding: 12px 14px; }
    .pending { display: grid; gap: 6px; }
    .pending p { margin: 0; }
    .sent { color: var(--color-success); margin: 0; }
    .pay-form { display: grid; gap: 12px; background: rgba(255, 255, 255, 0.03); border-radius: 10px; padding: 14px; }
    .form-title { font-size: 14px; font-weight: 600; margin: 4px 0 0; }
    .methods { border: 0; padding: 0; margin: 0; display: flex; gap: 16px; flex-wrap: wrap; }
    .methods legend { margin-block-end: 6px; }
    .choice { display: inline-flex; gap: 6px; align-items: center; cursor: pointer; }
    .hint { color: var(--text-secondary); font-size: 12px; }
    .form-actions { display: flex; gap: 10px; flex-wrap: wrap; }
    .history { list-style: none; margin: 0; padding: 0; display: grid; gap: 8px; }
    .row { border-block-end: 1px solid rgba(255, 255, 255, 0.06); padding-block-end: 8px; display: grid; gap: 4px; }
    .row-top { display: flex; justify-content: space-between; gap: 10px; align-items: center; }
    .amount { font-weight: 600; }
    .row-meta { display: flex; flex-wrap: wrap; gap: 4px 14px; color: var(--text-secondary); font-size: 13px; }
    .note { margin: 0; font-size: 13px; }
    .rejected { color: var(--color-error); }
    .muted { color: var(--text-secondary); margin: 0; }
  `]
})
export class SubscriptionPaymentsComponent {
  private api = inject(SubscriptionApi);
  private errors = inject(ErrorMessageService);

  readonly subscription = input.required<MySubscription>();
  /** A payment was reported: the parent may want to reload the subscription. */
  readonly reported = output<SubscriptionPayment>();

  readonly maxReference = FIELD_LENGTHS.paymentReference;
  readonly maxPhone = FIELD_LENGTHS.phone;

  readonly list = signal<PagedResult<SubscriptionPayment> | null>(null);
  readonly loadError = signal<string | null>(null);
  readonly page = signal(1);
  readonly pageCount = computed(() => {
    const l = this.list();
    return l ? Math.max(1, Math.ceil(l.totalCount / (l.pageSize || PAGE_SIZES.subscriptionPayments))) : 1;
  });
  /** The newest payment when it still waits (the server allows one at a time, and lists newest first). */
  readonly pending = computed(() => {
    const first = this.list()?.items[0];
    return first?.status === 'pending' ? first : null;
  });

  /** The ways PMS has an account for. */
  readonly methods = computed<SubscriptionPaymentMethod[]>(() => {
    const a = this.subscription().paymentAccounts;
    return [...(a?.instaPay ? ['instapay' as const] : []), ...(a?.vodafoneCash ? ['vodafoneCash' as const] : [])];
  });
  /** The cycles the shop's plan has a price for. */
  readonly cycles = computed<PaidCycle[]>(() => {
    const p = this.subscription().plan;
    return [...(p?.priceMonthly != null ? ['monthly' as const] : []), ...(p?.priceYearly != null ? ['yearly' as const] : [])];
  });
  readonly currency = computed(() => this.subscription().plan?.currencyCode ?? '');
  /** A shop with no billing cycle (the internal plan) has nothing to pay. */
  readonly canReport = computed(() =>
    this.methods().length > 0 && this.cycles().length > 0 && this.subscription().status.cycle !== 'none');

  readonly formOpen = signal(false);
  readonly tried = signal(false);
  readonly sending = signal(false);
  readonly submitError = signal<string | null>(null);
  readonly justSent = signal(false);

  method: SubscriptionPaymentMethod = 'instapay';
  cycle: PaidCycle = 'monthly';
  amount: number | null = null;
  reference = '';
  payer = '';
  /** One id per form: a second press returns the first payment. */
  private clientRequestId = uuidv7();

  constructor() { this.load(1); }

  load(page: number): void {
    this.loadError.set(null);
    this.api.payments(page).subscribe({
      next: l => { this.list.set(l); this.page.set(page); },
      error: e => this.loadError.set(this.errors.message(e)),
    });
  }

  openForm(): void {
    const cycle = this.subscription().status.cycle;
    this.method = this.methods()[0];
    this.cycle = this.cycles().includes(cycle as PaidCycle) ? cycle as PaidCycle : this.cycles()[0];
    this.amount = this.priceOf(this.cycle);
    this.reference = '';
    this.payer = '';
    this.tried.set(false);
    this.submitError.set(null);
    this.justSent.set(false);
    this.clientRequestId = uuidv7();
    this.formOpen.set(true);
  }

  onCycle(cycle: PaidCycle): void {
    this.amount = this.priceOf(cycle);
  }

  amountValid(): boolean {
    return this.amount != null && this.amount > 0;
  }

  submit(): void {
    this.tried.set(true);
    if (!this.amountValid() || !this.reference.trim() || !this.payer.trim()) return;
    this.sending.set(true);
    this.submitError.set(null);
    this.api.reportPayment({
      clientRequestId: this.clientRequestId, method: this.method, cycle: this.cycle,
      amount: this.amount!, reference: this.reference.trim(), payerNumber: this.payer.trim(),
    }).subscribe({
      next: p => {
        this.sending.set(false);
        this.formOpen.set(false);
        this.justSent.set(true);
        this.reported.emit(p);
        this.load(1);
      },
      error: e => { this.sending.set(false); this.submitError.set(this.errors.message(e)); },
    });
  }

  private priceOf(cycle: PaidCycle): number | null {
    const p = this.subscription().plan;
    return (cycle === 'yearly' ? p?.priceYearly : p?.priceMonthly) ?? null;
  }
}
