import { Component, effect, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective } from '@jsverse/transloco';
import { ErrorMessageService } from '@pms/core/i18n/error-message.service';
import { DialogDirective } from '@pms/shared/directives/dialog.directive';
import { ADMIN_PAGE_SIZE, MAX_ADMIN_NOTE, MAX_PAYMENT_REFERENCE, MAX_PHONE } from '../../../core/admin-constants';
import {
  PAID_CYCLES, PAYMENT_METHODS, PagedResult, PaidCycle, PaymentMethod, Plan, PlatformPayment, TenantDetail,
} from '../../../core/tenant.models';
import { TenantsApiService } from '../../../core/tenants-api.service';
import { AdminPagerComponent } from '../../../shared/admin-pager.component';
import { PaymentTableComponent } from '../../payments/payment-table.component';

/**
 * A shop's subscription payments, newest first, with Confirm and Reject on one that waits; and
 * "Record a payment" for money the owner sent another way, which is confirmed at once and moves the
 * shop's period on.
 */
@Component({
  selector: 'admin-tenant-payments',
  imports: [TranslocoDirective, FormsModule, DialogDirective, AdminPagerComponent, PaymentTableComponent],
  template: `
    <ng-container *transloco="let t">
      <div class="head">
        <p class="lead">{{ t('payments.tabLead') }}</p>
        <button type="button" class="btn-primary" (click)="openRecord()" [disabled]="!shop().subscription.status"
                data-testid="record-payment">{{ t('payments.record.action') }}</button>
      </div>
      @if (done(); as key) { <div class="auth-success" role="status" data-testid="payment-done">{{ t(key) }}</div> }
      @if (error(); as message) {
        <div class="empty-state error" role="alert">
          <div>{{ message }}</div>
          <button type="button" class="btn-ghost" (click)="load(page())">{{ t('common.tryAgain') }}</button>
        </div>
      } @else if (result(); as r) {
        @if (r.items.length === 0) {
          <p class="empty-state">{{ t('payments.noneForShop') }}</p>
        } @else {
          <admin-payment-table [rows]="r.items" [showShop]="false" [sort]="sort()" (sortChange)="setSort($event)" (decided)="onDecided($event)" />
          <admin-pager [page]="r.page" [total]="r.totalCount" [pageSize]="pageSize" (pageChange)="load($event)" />
        }
      } @else {
        <p class="empty-state" role="status">{{ t('common.loading') }}</p>
      }

      @if (recording()) {
        <div class="modal-overlay open" (click)="$event.target === $event.currentTarget ? close() : null">
          <div class="modal-panel" appDialog (dialogClose)="close()">
            <form (ngSubmit)="record()" novalidate>
              <div class="modal-header">
                <div class="modal-title">{{ t('payments.record.title') }}</div>
                <button type="button" class="modal-close" (click)="close()" [attr.aria-label]="t('common.close')">
                  <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true"><line x1="18" y1="6" x2="6" y2="18"/><line x1="6" y1="6" x2="18" y2="18"/></svg>
                </button>
              </div>
              <div class="modal-body">
                <p class="dialog-lead">{{ t('payments.record.lead', { name: shop().name }) }}</p>
                <fieldset class="choices">
                  <legend class="form-label">{{ t('payments.columns.method') }}</legend>
                  @for (m of methods; track m) {
                    <label class="choice"><input type="radio" name="method" [value]="m" [(ngModel)]="method"> {{ t('subscription.method.' + m) }}</label>
                  }
                </fieldset>
                <div class="form-row">
                  <div class="form-group">
                    <label class="form-label" for="rec-cycle">{{ t('payments.record.cycle') }}</label>
                    <select class="form-input" id="rec-cycle" name="cycle" [(ngModel)]="cycle" (ngModelChange)="amount = priceOf($event)">
                      @for (c of cycles; track c) { <option [value]="c">{{ t('subscription.cycle.' + c) }}</option> }
                    </select>
                  </div>
                  <div class="form-group">
                    <label class="form-label" for="rec-amount">{{ t('payments.columns.amount') }}</label>
                    <input class="form-input" type="number" id="rec-amount" name="amount" inputmode="decimal" min="0" step="any"
                           [(ngModel)]="amount" [attr.aria-invalid]="tried() && !(amount! > 0)">
                    @if (tried() && !(amount! > 0)) { <span class="error-msg">{{ t('payments.record.amountRequired') }}</span> }
                  </div>
                </div>
                <div class="form-group">
                  <label class="form-label" for="rec-reference">{{ t('payments.columns.reference') }}</label>
                  <input class="form-input" id="rec-reference" name="reference" dir="auto" autocomplete="off" [attr.maxlength]="maxReference"
                         [(ngModel)]="reference" [attr.aria-invalid]="tried() && !reference.trim()" data-testid="record-reference">
                  @if (tried() && !reference.trim()) { <span class="error-msg">{{ t('payments.record.referenceRequired') }}</span> }
                </div>
                <div class="form-group">
                  <label class="form-label" for="rec-payer">{{ t('payments.record.payer') }}</label>
                  <input class="form-input" id="rec-payer" name="payer" dir="auto" inputmode="tel" [attr.maxlength]="maxPhone" [(ngModel)]="payer">
                </div>
                <div class="form-group">
                  <label class="form-label" for="rec-note">{{ t('tenants.dialog.note') }}</label>
                  <textarea class="form-input note-input" id="rec-note" name="note" [(ngModel)]="note" [attr.maxlength]="maxNote" rows="2" dir="auto"></textarea>
                </div>
                <p class="hint">{{ t('payments.record.hint') }}</p>
                @if (dialogError(); as message) { <div class="auth-error" role="alert">{{ message }}</div> }
              </div>
              <div class="modal-footer">
                <button type="button" class="btn-secondary" (click)="close()">{{ t('common.cancel') }}</button>
                <button type="submit" class="btn-primary" [disabled]="saving()" data-testid="confirm-record">
                  {{ saving() ? t('common.saving') : t('payments.record.confirmButton') }}
                </button>
              </div>
            </form>
          </div>
        </div>
      }
    </ng-container>
  `,
  styles: [`
    .head { display: flex; gap: 12px; align-items: center; justify-content: space-between; flex-wrap: wrap; margin-block-end: 12px; }
    .lead { color: var(--text-secondary); margin: 0; }
    .choices { border: 0; padding: 0; margin: 0 0 12px; display: flex; gap: 16px; flex-wrap: wrap; }
    .choice { display: flex; gap: 8px; align-items: center; }
    .note-input { resize: vertical; }
    .hint { color: var(--text-secondary); font-size: 13px; margin: 0; }
    .auth-success { margin-block-end: 12px; }
  `],
})
export class TenantPaymentsComponent {
  private api = inject(TenantsApiService);
  private errors = inject(ErrorMessageService);

  readonly shop = input.required<TenantDetail>();
  /** A payment was confirmed, rejected or recorded: the shop's subscription and timeline changed. */
  readonly changed = output<void>();

  readonly pageSize = ADMIN_PAGE_SIZE;
  readonly maxReference = MAX_PAYMENT_REFERENCE;
  readonly maxPhone = MAX_PHONE;
  readonly maxNote = MAX_ADMIN_NOTE;
  readonly methods = PAYMENT_METHODS;
  readonly cycles = PAID_CYCLES;

  readonly result = signal<PagedResult<PlatformPayment> | null>(null);
  readonly error = signal<string | null>(null);
  readonly page = signal(1);
  readonly sort = signal('');
  readonly done = signal<string | null>(null);

  readonly recording = signal(false);
  readonly saving = signal(false);
  readonly tried = signal(false);
  readonly dialogError = signal<string | null>(null);
  private plan: Plan | null = null;
  method: PaymentMethod = 'instapay';
  cycle: PaidCycle = 'monthly';
  amount: number | null = null;
  reference = '';
  payer = '';
  note = '';

  constructor() {
    effect(() => { if (this.shop().id) this.load(1); });
  }

  load(page: number): void {
    this.error.set(null);
    this.api.payments({ tenantId: this.shop().id, sort: this.sort(), page }).subscribe({
      next: r => { this.result.set(r); this.page.set(page); },
      error: e => this.error.set(this.errors.message(e)),
    });
  }

  setSort(sort: string): void { this.sort.set(sort); this.load(1); }

  onDecided(p: PlatformPayment): void {
    this.done.set(p.status === 'confirmed' ? 'payments.confirm.done' : 'payments.reject.done');
    this.load(this.page());
    this.changed.emit();
  }

  openRecord(): void {
    const sub = this.shop().subscription;
    this.method = 'instapay';
    this.cycle = sub.cycle === 'yearly' ? 'yearly' : 'monthly';
    this.reference = '';
    this.payer = '';
    this.note = '';
    this.tried.set(false);
    this.dialogError.set(null);
    this.amount = null;
    this.recording.set(true);
    // The plan's price for the cycle, as a start; the admin types what was actually sent.
    this.api.plans().subscribe(r => {
      this.plan = r.items.find(p => p.id === sub.planId) ?? null;
      if (this.amount == null) this.amount = this.priceOf(this.cycle);
    });
  }

  close(): void { if (!this.saving()) this.recording.set(false); }

  priceOf(cycle: PaidCycle): number | null {
    return (cycle === 'yearly' ? this.plan?.priceYearly : this.plan?.priceMonthly) ?? null;
  }

  record(): void {
    this.tried.set(true);
    if (!(this.amount! > 0) || !this.reference.trim() || this.saving()) return;
    this.saving.set(true);
    this.dialogError.set(null);
    this.api.recordPayment({
      tenantId: this.shop().id, method: this.method, cycle: this.cycle, amount: this.amount!,
      reference: this.reference.trim(), payerNumber: this.payer.trim() || null, note: this.note.trim() || null,
    }).subscribe({
      next: () => {
        this.saving.set(false);
        this.recording.set(false);
        this.done.set('payments.record.done');
        this.load(1);
        this.changed.emit();
      },
      error: e => { this.saving.set(false); this.dialogError.set(this.errors.message(e)); },
    });
  }
}
