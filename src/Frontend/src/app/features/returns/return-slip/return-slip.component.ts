import { Component, ElementRef, OnInit, computed, inject, input } from '@angular/core';
import { AuthService } from '../../../core/auth/auth.service';
import { ReceiptSettingsService } from '../../../core/settings/receipt-settings.service';
import { LocaleFormatService } from '../../../core/i18n/locale-format.service';
import { TimeZoneService } from '../../../core/time/time-zone.service';
import { PaymentMethodCode } from '../../../core/models/pos.models';
import { ReturnConditionCode, ReturnReasonCode, SalesReturn } from '../../../core/models/return.models';
import { RECEIPT_METHOD_LABELS, printReceipt } from '../../pos/receipt/print-receipt';

/** Reasons and conditions as printed — slips are English-only, like receipts. */
const REASON_LABELS: Record<ReturnReasonCode, string> = {
  wrongSize: 'Wrong size', defective: 'Defective', changedMind: 'Changed mind',
  wrongItem: 'Wrong item', notAsDescribed: 'Not as described',
};
const CONDITION_LABELS: Record<ReturnConditionCode, string> = {
  good: 'Good', likeNew: 'Like new', damaged: 'Damaged', poor: 'Poor',
};

/**
 * The printed return slip: what came back and what was refunded. English-only by product decision,
 * like the sale receipt (see ReceiptComponent) — it never shows on screen and is marked
 * `lang="en" dir="ltr"`. Names and the note are data and print as entered.
 */
@Component({
  selector: 'app-return-slip',
  standalone: true,
  styles: [':host { display: none; }'],
  template: `
    @if (salesReturn(); as r) {
      <div class="receipt-print" lang="en" dir="ltr">
        <div class="r-center r-strong r-data">{{ tenantName() }}</div>
        @if (receipt().headerNote; as note) { <div class="r-center r-data">{{ note }}</div> }
        <div class="r-center r-data">{{ r.store }}</div>
        @if (receipt().showStoreAddress && r.storeAddress) { <div class="r-center r-data">{{ r.storeAddress }}</div> }
        @if (receipt().showBusinessPhone && receipt().businessPhone) { <div class="r-center">Tel {{ receipt().businessPhone }}</div> }
        <div class="r-rule"></div>
        <div class="r-center r-strong">*** RETURN ***</div>
        <div class="r-row"><span>Return</span><span>R-{{ r.number }}</span></div>
        <div class="r-row"><span>Date</span><span>{{ format.receiptDate(r.returnDateTime, zones.forStore(r.storeId)) }}</span></div>
        <div class="r-row"><span>Processed by</span><span>{{ r.user }}</span></div>
        <div class="r-row"><span>Original receipt</span><span>#{{ r.orderNumber }}</span></div>
        @if (r.orderStore !== r.store) {
          <div class="r-row"><span>Sold at</span><span class="r-data">{{ r.orderStore }}</span></div>
        }
        <div class="r-row"><span>Sale date</span><span>{{ format.receiptDate(r.orderDateTime, zones.forStore(r.orderStoreId)) }}</span></div>
        <div class="r-row"><span>Reason</span><span>{{ reasonLabel(r.reason) }}</span></div>
        @if (r.note) { <div class="r-row"><span>Note</span><span class="r-data">{{ r.note }}</span></div> }
        <div class="r-rule"></div>
        @for (line of r.lines; track line.orderLineId) {
          <div class="r-line">
            <div class="r-data">{{ line.productName }}</div>
            <div class="r-row r-muted">
              <span>{{ line.sku }} · {{ line.quantity }} · {{ conditionLabel(line.condition) }}@if (!line.restock) { · not restocked }</span>
              <span>{{ format.receiptMoney(line.refundAmount) }}</span>
            </div>
          </div>
        }
        <div class="r-rule"></div>
        <div class="r-row r-strong r-total"><span>REFUND</span><span>{{ format.receiptMoney(r.refundTotal) }}</span></div>
        @if (r.pointsRefunded > 0 || r.creditedToBalance > 0) {
          @if (r.pointsRefunded > 0) {
            <div class="r-row"><span>Points back ({{ r.pointsRefunded }} pts)</span><span>{{ format.receiptMoney(r.pointsRefundValue) }}</span></div>
          }
          @if (r.creditedToBalance > 0) {
            <div class="r-row"><span>Off balance due</span><span>{{ format.receiptMoney(r.creditedToBalance) }}</span></div>
          }
          <div class="r-row"><span>{{ methodLabel(r.refundMethod) }}</span><span>{{ format.receiptMoney(r.cashRefund) }}</span></div>
        } @else {
          <div class="r-row"><span>Refunded as</span><span>{{ methodLabel(r.refundMethod) }}</span></div>
        }
        @if (r.pointsReversed > 0) {
          <div class="r-row"><span>Points reversed</span><span>-{{ r.pointsReversed }}</span></div>
        }
        <div class="r-rule"></div>
        <div class="r-center">Items returned: {{ itemCount() }}</div>
        @if (receipt().footerMessage; as footer) { <div class="r-center r-data">{{ footer }}</div> }
      </div>
    }
  `,
})
export class ReturnSlipComponent implements OnInit {
  readonly format = inject(LocaleFormatService);
  /** Each date in its branch's time zone, as on the sale's receipt. */
  readonly zones = inject(TimeZoneService);
  private auth = inject(AuthService);
  private host = inject<ElementRef<HTMLElement>>(ElementRef);
  private receiptSettings = inject(ReceiptSettingsService);
  /** Settings → Receipts: the same header and footer as sale receipts. */
  readonly receipt = this.receiptSettings.settings;

  salesReturn = input<SalesReturn | null>(null);

  ngOnInit(): void { this.receiptSettings.ensureLoaded(); }

  readonly tenantName = computed(() => this.auth.user()?.tenantName ?? '');
  readonly itemCount = computed(() => (this.salesReturn()?.lines ?? []).reduce((sum, l) => sum + l.quantity, 0));

  reasonLabel(code: ReturnReasonCode): string { return REASON_LABELS[code] ?? code; }
  conditionLabel(code: ReturnConditionCode): string { return CONDITION_LABELS[code] ?? code; }
  methodLabel(method: PaymentMethodCode): string { return RECEIPT_METHOD_LABELS[method] ?? method; }

  print(): void {
    const slip = this.host.nativeElement.querySelector('.receipt-print');
    if (slip) printReceipt(slip, 'Return');
  }
}
