import { Component, OnInit, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { FIELD_LENGTHS, PRICING_LIMITS } from '../../../core/config/app-constants';
import { LocaleFormatService } from '../../../core/i18n/locale-format.service';
import { LOCALE_PIPES } from '../../../shared/pipes/locale-format.pipes';
import { DiscountKindCode, ManualDiscount } from '../state/pricing-engine';
import { round2 } from '../state/sale-math';

/**
 * The cashier's discount on one line or on the whole sale: a percent or an amount, with an optional
 * reason. A line discount replaces any promotion on that line. Checked here against what it would be
 * taken off; the server checks again at checkout.
 */
@Component({
  selector: 'app-discount-dialog',
  standalone: true,
  imports: [FormsModule, TranslocoDirective, ...LOCALE_PIPES],
  template: `
    <ng-container *transloco="let t">
      <div class="modal-overlay open" (click)="$event.target===$event.currentTarget ? closed.emit() : null">
        <form class="modal-panel discount-panel" role="dialog" aria-modal="true" [attr.aria-label]="title()" novalidate (ngSubmit)="apply()">
          <div class="modal-header">
            <div>
              <div class="modal-title">{{ title() }}</div>
              <div class="discount-base">{{ t('pos.discount.of', { amount: (base() | money) }) }}</div>
            </div>
            <button type="button" class="modal-close" (click)="closed.emit()" [attr.aria-label]="t('common.close')"><svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true"><line x1="18" y1="6" x2="6" y2="18"/><line x1="6" y1="6" x2="18" y2="18"/></svg></button>
          </div>
          <div class="modal-body">
            @if (replacesPromotion()) { <div class="discount-note">{{ t('pos.discount.replacesPromotion') }}</div> }
            <div class="payment-methods" role="radiogroup" [attr.aria-label]="t('pos.discount.kind')">
              @for (k of kinds; track k) {
                <button type="button" class="pm-btn" role="radio" [attr.aria-checked]="kind()===k" [class.selected]="kind()===k" (click)="kind.set(k)">
                  {{ t('pos.discount.kinds.' + k) }}
                </button>
              }
            </div>
            <div class="form-group">
              <label class="form-label" for="discount-value">{{ t(kind() === 'percent' ? 'pos.discount.percent' : 'pos.discount.amount') }}</label>
              <div class="cash-input-wrap">
                <span class="currency-sign">{{ kind() === 'percent' ? '%' : format.currencySymbol }}</span>
                <input id="discount-value" name="value" type="number" class="cash-input" [(ngModel)]="value" min="0" step="0.01" dir="ltr" autocomplete="off">
              </div>
              @if (preview() !== null) { <div class="discount-preview">{{ t('pos.discount.preview', { amount: (preview()! | money) }) }}</div> }
            </div>
            <div class="form-group">
              <label class="form-label" for="discount-reason">{{ t('pos.discount.reason') }}</label>
              <input id="discount-reason" name="reason" class="form-input" [(ngModel)]="reason" [maxlength]="lengths.discountReason"
                     [placeholder]="t('common.optional')" autocomplete="off">
            </div>
            @if (error()) { <div class="error-msg" role="alert" style="color:var(--color-error)">{{ error() }}</div> }
          </div>
          <div class="modal-footer">
            @if (current()) {
              <button type="button" class="btn-secondary discount-remove" (click)="applied.emit(null)">{{ t('pos.discount.remove') }}</button>
            }
            <button type="button" class="btn-secondary" (click)="closed.emit()">{{ t('common.cancel') }}</button>
            <button type="submit" class="btn-primary">{{ t('pos.discount.apply') }}</button>
          </div>
        </form>
      </div>
    </ng-container>
  `,
  styles: [`
    .discount-panel { max-width: 440px; }
    .discount-base { font-size: 13px; color: var(--text-muted); margin-top: 2px; }
    .discount-note { font-size: 12px; color: var(--color-warning, #f59e0b); margin-bottom: 12px; }
    .discount-preview { font-size: 12px; color: var(--text-muted); margin-top: 6px; }
    .payment-methods { display: grid; grid-template-columns: 1fr 1fr; gap: 8px; margin-bottom: 16px; }
    .modal-footer .discount-remove { margin-inline-end: auto; }
  `],
})
export class DiscountDialogComponent implements OnInit {
  readonly format = inject(LocaleFormatService);
  private transloco = inject(TranslocoService);

  /** Dialog title (the line's product name, or "discount on the sale"). */
  title = input.required<string>();
  /** What the discount would be taken off. */
  base = input.required<number>();
  current = input<ManualDiscount | null>(null);
  /** The line has a promotion that this discount would replace. */
  replacesPromotion = input(false);
  /** A discount on the whole sale (else one line): which "can't be free" message it gets. */
  forSale = input(false);

  applied = output<ManualDiscount | null>();
  closed = output<void>();

  readonly kinds: DiscountKindCode[] = ['percent', 'amount'];
  readonly lengths = FIELD_LENGTHS;

  kind = signal<DiscountKindCode>('percent');
  value: number | null = null;
  reason = '';
  error = signal<string | null>(null);

  ngOnInit(): void {
    const c = this.current();
    if (c) { this.kind.set(c.kind); this.value = c.value; this.reason = c.reason ?? ''; }
  }

  /** What it comes to, before rounding is checked by the engine. */
  preview(): number | null {
    if (!this.value || this.value <= 0) return null;
    return this.kind() === 'percent' ? round2(this.base() * this.value / 100) : round2(this.value);
  }

  apply(): void {
    const value = this.value ?? 0;
    if (value <= 0 || (this.kind() === 'percent' && value >= PRICING_LIMITS.maxPercent)) {
      this.error.set(this.transloco.translate('errors.DISCOUNT.INVALID_VALUE', { max: PRICING_LIMITS.maxPercent }));
      return;
    }
    if ((this.preview() ?? 0) > this.base()) {
      this.error.set(this.transloco.translate('errors.DISCOUNT.EXCEEDS_PRICE', { max: this.format.money(this.base()) }));
      return;
    }
    // Only a buy-X-get-Y promotion makes an item free; a typed discount must leave something to pay.
    if (this.base() > 0 && (this.preview() ?? 0) >= this.base()) {
      const code = this.forSale() ? 'errors.DISCOUNT.FREE_SALE' : 'errors.DISCOUNT.FREE_ITEM';
      this.error.set(this.transloco.translate(code, { max: this.format.money(this.base()) }));
      return;
    }
    this.applied.emit({ kind: this.kind(), value, reason: this.reason.trim() || null });
  }
}
