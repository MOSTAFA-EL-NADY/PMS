import { Component, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { TranslocoDirective } from '@jsverse/transloco';
import { ErrorMessageService } from '@pms/core/i18n/error-message.service';
import { DialogDirective } from '@pms/shared/directives/dialog.directive';
import { SortHeaderComponent } from '@pms/shared/components/sort-header/sort-header.component';
import { MAX_ADMIN_NOTE, MAX_REJECT_REASON } from '../../core/admin-constants';
import { PlatformPayment } from '../../core/tenant.models';
import { TenantsApiService } from '../../core/tenants-api.service';
import { AdminDatePipe } from '../../shared/admin-date.pipe';
import { AdminMoneyPipe } from '../../shared/admin-money.pipe';

type Decision = 'confirm' | 'reject';

/**
 * Subscription payments in a table (cards on a phone), with Confirm and Reject on the ones that
 * wait. Confirming moves the shop's period on by the payment's cycle; rejecting asks for a reason
 * the shop's owner sees. The payments screen and a shop's Payments tab both use it.
 */
@Component({
  selector: 'admin-payment-table',
  imports: [TranslocoDirective, FormsModule, RouterLink, DialogDirective, SortHeaderComponent, AdminDatePipe, AdminMoneyPipe],
  template: `
    <ng-container *transloco="let t">
      <div class="table-scroll">
        <table class="data-table cards">
          <thead>
            <tr [attr.data-label]="t('payments.sortBy')">
              @if (showShop()) { <th>{{ t('payments.columns.shop') }}</th> }
              <th appSort="amount" descFirst [sort]="sort()" (sortChange)="sortChange.emit($event)">{{ t('payments.columns.amount') }}</th>
              <th>{{ t('payments.columns.method') }}</th>
              <th>{{ t('payments.columns.reference') }}</th>
              <th class="col-wide">{{ t('payments.columns.payer') }}</th>
              <th appSort="reportedAt" descFirst [sort]="sort()" (sortChange)="sortChange.emit($event)">{{ t('payments.columns.reported') }}</th>
              <th>{{ t('payments.columns.status') }}</th>
              <th><span class="visually-hidden">{{ t('payments.columns.actions') }}</span></th>
            </tr>
          </thead>
          <tbody>
            @for (p of rows(); track p.id) {
              <tr data-testid="payment-row">
                @if (showShop()) {
                  <td class="cell-title" [attr.data-label]="t('payments.columns.shop')">
                    <a [routerLink]="['/tenants', p.tenantId]" [queryParams]="{ tab: 'payments' }" class="data">{{ p.tenantName }}</a>
                  </td>
                }
                <td [class.cell-title]="!showShop()" [attr.data-label]="t('payments.columns.amount')">
                  <span class="amount">{{ p.amount | adminMoney: p.currencyCode }}</span>
                  <span class="sub">{{ t('subscription.cycle.' + p.cycle) }}</span>
                  @if (p.amountDiffers && p.expectedAmount != null) {
                    <span class="differs" data-testid="amount-differs">{{ t('payments.differs', { price: (p.expectedAmount | adminMoney: p.currencyCode) }) }}</span>
                  }
                </td>
                <td [attr.data-label]="t('payments.columns.method')">{{ t('subscription.method.' + p.method) }}</td>
                <td [attr.data-label]="t('payments.columns.reference')"><bdi class="data mono" dir="auto">{{ p.reference }}</bdi></td>
                <td class="col-wide" [attr.data-label]="t('payments.columns.payer')"><bdi class="data" dir="auto">{{ p.payerNumber || '—' }}</bdi></td>
                <td [attr.data-label]="t('payments.columns.reported')">
                  {{ p.reportedAt | adminDate }}
                  <span class="sub">{{ p.source === 'pms' ? t('payments.source.pms') : (p.reportedByName ? p.reportedByName : t('payments.source.shop')) }}</span>
                </td>
                <td [attr.data-label]="t('payments.columns.status')">
                  <span class="badge" [class.badge-success]="p.status === 'confirmed'" [class.badge-warning]="p.status === 'pending'"
                        [class.badge-error]="p.status === 'rejected'" data-testid="payment-status">
                    <span class="badge-dot"></span>{{ t('payments.status.' + p.status) }}
                  </span>
                  @if (p.status === 'confirmed' && p.periodTo) { <span class="sub">{{ t('payments.until', { date: (p.periodTo | adminDate:'date') }) }}</span> }
                  @if (p.status === 'rejected' && p.rejectReason) { <span class="sub data">{{ p.rejectReason }}</span> }
                </td>
                <td class="cell-actions">
                  @if (p.status === 'pending') {
                    <div class="row-actions">
                      <button type="button" class="btn-primary" (click)="open('confirm', p)" data-testid="confirm-payment">{{ t('payments.confirm.action') }}</button>
                      <button type="button" class="btn-secondary" (click)="open('reject', p)" data-testid="reject-payment">{{ t('payments.reject.action') }}</button>
                    </div>
                  }
                </td>
              </tr>
            }
          </tbody>
        </table>
      </div>

      @if (dialog(); as d) {
        <div class="modal-overlay open" (click)="$event.target === $event.currentTarget ? close() : null">
          <div class="modal-panel" appDialog (dialogClose)="close()">
            <form (ngSubmit)="decide()" novalidate>
              <div class="modal-header">
                <div class="modal-title">{{ t('payments.' + d.kind + '.title') }}</div>
                <button type="button" class="modal-close" (click)="close()" [attr.aria-label]="t('common.close')">
                  <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true"><line x1="18" y1="6" x2="6" y2="18"/><line x1="6" y1="6" x2="18" y2="18"/></svg>
                </button>
              </div>
              <div class="modal-body">
                <p class="dialog-lead">{{ t('payments.' + d.kind + '.lead', {
                  name: d.payment.tenantName, amount: (d.payment.amount | adminMoney: d.payment.currencyCode),
                  method: t('subscription.method.' + d.payment.method), cycle: t('subscription.cycle.' + d.payment.cycle) }) }}</p>
                @if (d.kind === 'confirm' && d.payment.amountDiffers && d.payment.expectedAmount != null) {
                  <p class="differs">{{ t('payments.differs', { price: (d.payment.expectedAmount | adminMoney: d.payment.currencyCode) }) }}</p>
                }
                <div class="form-group">
                  @if (d.kind === 'reject') {
                    <label class="form-label" for="pay-reason">{{ t('payments.reject.reason') }}</label>
                    <textarea class="form-input note-input" id="pay-reason" name="reason" [(ngModel)]="text" [attr.maxlength]="maxReason"
                              rows="3" dir="auto" [attr.aria-invalid]="tried() && !text.trim()" data-testid="reject-reason"></textarea>
                    <p class="hint">{{ t('payments.reject.hint') }}</p>
                    @if (tried() && !text.trim()) { <span class="error-msg">{{ t('payments.reject.required') }}</span> }
                  } @else {
                    <label class="form-label" for="pay-note">{{ t('tenants.dialog.note') }}</label>
                    <textarea class="form-input note-input" id="pay-note" name="note" [(ngModel)]="text" [attr.maxlength]="maxNote" rows="2" dir="auto"></textarea>
                  }
                </div>
                @if (error(); as message) { <div class="auth-error" role="alert">{{ message }}</div> }
              </div>
              <div class="modal-footer">
                <button type="button" class="btn-secondary" (click)="close()">{{ t('common.cancel') }}</button>
                <button type="submit" [class]="d.kind === 'reject' ? 'btn-danger' : 'btn-primary'" [disabled]="saving()" data-testid="decide-payment">
                  {{ saving() ? t('common.saving') : t('payments.' + d.kind + '.confirmButton') }}
                </button>
              </div>
            </form>
          </div>
        </div>
      }
    </ng-container>
  `,
  styles: [`
    .amount { font-weight: 600; }
    .sub { display: block; color: var(--text-secondary); font-size: 12px; }
    .differs { display: block; color: var(--color-warning); font-size: 12px; }
    .mono { font-variant-numeric: tabular-nums; }
    .row-actions { display: flex; gap: 6px; flex-wrap: wrap; justify-content: flex-end; }
    .row-actions button { height: 32px; padding: 0 12px; }
    .note-input { resize: vertical; }
    .hint { color: var(--text-secondary); font-size: 13px; margin: 6px 0 0; }
  `],
})
export class PaymentTableComponent {
  private api = inject(TenantsApiService);
  private errors = inject(ErrorMessageService);

  readonly rows = input.required<PlatformPayment[]>();
  readonly showShop = input(true);
  readonly sort = input('');
  readonly sortChange = output<string>();
  /** A payment was confirmed or rejected (the updated row). */
  readonly decided = output<PlatformPayment>();

  readonly maxNote = MAX_ADMIN_NOTE;
  readonly maxReason = MAX_REJECT_REASON;
  readonly dialog = signal<{ kind: Decision; payment: PlatformPayment } | null>(null);
  readonly saving = signal(false);
  readonly tried = signal(false);
  readonly error = signal<string | null>(null);
  text = '';

  open(kind: Decision, payment: PlatformPayment): void {
    this.text = '';
    this.tried.set(false);
    this.error.set(null);
    this.dialog.set({ kind, payment });
  }

  close(): void { this.dialog.set(null); }

  decide(): void {
    const d = this.dialog();
    if (!d) return;
    this.tried.set(true);
    if (d.kind === 'reject' && !this.text.trim()) return;
    this.saving.set(true);
    const call = d.kind === 'confirm' ? this.api.confirmPayment(d.payment.id, this.text) : this.api.rejectPayment(d.payment.id, this.text);
    call.subscribe({
      next: p => { this.saving.set(false); this.dialog.set(null); this.decided.emit(p); },
      error: e => { this.saving.set(false); this.error.set(this.errors.message(e)); },
    });
  }
}
