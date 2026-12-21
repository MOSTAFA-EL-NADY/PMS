import { Component, ElementRef, OnInit, computed, inject, input } from '@angular/core';
import { AuthService } from '../../../core/auth/auth.service';
import { ReceiptSettingsService } from '../../../core/settings/receipt-settings.service';
import { LocaleFormatService } from '../../../core/i18n/locale-format.service';
import { TimeZoneService } from '../../../core/time/time-zone.service';
import { PaymentMethodCode, SalesOrder, SalesOrderLine } from '../../../core/models/pos.models';
import { SaleDiscount } from '../../../core/models/pricing.models';
import { RECEIPT_METHOD_LABELS, printReceipt } from './print-receipt';

/**
 * The printed receipt. Printed receipts are English-only by product decision, so this (and the
 * return slip) are the templates whose labels are not translation keys: it never shows on screen
 * (the host is hidden) and it is marked `lang="en" dir="ltr"`. Product and store names are data
 * and print as entered.
 *
 * `print()` goes through {@link printReceipt}, so the printout is independent of the dark app
 * theme, the RTL page and whatever dialog is open.
 */
@Component({
  selector: 'app-receipt',
  standalone: true,
  styles: [':host { display: none; }'],
  template: `
    @if (order(); as o) {
      <div class="receipt-print" lang="en" dir="ltr">
        <div class="r-center r-strong r-data">{{ tenantName() }}</div>
        @if (receipt().headerNote; as note) { <div class="r-center r-data">{{ note }}</div> }
        <div class="r-center r-data">{{ o.store }}</div>
        @if (receipt().showStoreAddress && o.storeAddress) { <div class="r-center r-data">{{ o.storeAddress }}</div> }
        @if (receipt().showBusinessPhone && receipt().businessPhone) { <div class="r-center">Tel {{ receipt().businessPhone }}</div> }
        <div class="r-rule"></div>
        @if (o.status === 'PendingSync') {
          <div class="r-row"><span>Offline ref</span><span>{{ o.number }}</span></div>
        } @else {
          <div class="r-row"><span>Receipt</span><span>#{{ o.number }}</span></div>
        }
        <div class="r-row"><span>Date</span><span>{{ format.receiptDate(o.transactionDateTime, zones.forStore(o.storeId)) }}</span></div>
        <div class="r-row"><span>Cashier</span><span>{{ o.cashier }}</span></div>
        @if (o.customer) {
          <div class="r-row"><span>Customer</span><span class="r-data">{{ o.customer }}</span></div>
        }
        @if (o.status === 'PendingSync') {
          <div class="r-center r-strong">*** OFFLINE SALE ***</div>
          <div class="r-center r-muted">Receipt number assigned on sync</div>
        }
        @if (o.status === 'Voided') {
          <div class="r-rule"></div>
          <div class="r-center r-strong">*** VOIDED ***</div>
          @if (o.voidedAt) { <div class="r-row"><span>Voided</span><span>{{ format.receiptDate(o.voidedAt, zones.forStore(o.storeId)) }}</span></div> }
          @if (o.voidReason) { <div class="r-row"><span>Reason</span><span class="r-data">{{ o.voidReason }}</span></div> }
        }
        <div class="r-rule"></div>
        @for (line of o.lines; track line.variantId) {
          <div class="r-line">
            <div class="r-data">{{ line.productName }}</div>
            <div class="r-row r-muted">
              <span>{{ line.sku }} · {{ line.quantity }} x {{ format.receiptMoney(line.unitPrice) }}</span>
              <span>{{ format.receiptMoney(gross(line)) }}</span>
            </div>
            @for (d of lineDiscounts(o, line); track $index) {
              <div class="r-row r-muted"><span class="r-data r-indent">{{ discountLabel(d) }}</span><span>-{{ format.receiptMoney(d.amount) }}</span></div>
            }
          </div>
        }
        <div class="r-rule"></div>
        <div class="r-row"><span>Subtotal</span><span>{{ format.receiptMoney(o.subTotal) }}</span></div>
        @if (orderDiscount(o); as d) {
          <div class="r-row"><span class="r-data">{{ discountLabel(d) }}</span><span>-{{ format.receiptMoney(d.amount) }}</span></div>
        }
        @if (o.discountTotal > 0) {
          <div class="r-row r-strong"><span>You saved</span><span>{{ format.receiptMoney(o.discountTotal) }}</span></div>
        }
        @if (o.taxTotal > 0) {
          <div class="r-row"><span>Tax</span><span>{{ format.receiptMoney(o.taxTotal) }}</span></div>
        }
        <div class="r-row r-strong r-total"><span>TOTAL</span><span>{{ format.receiptMoney(o.totalAmount) }}</span></div>
        <div class="r-rule"></div>
        @for (p of o.payments; track $index) {
          <div class="r-row"><span>{{ methodLabel(p.method) }}@if (p.reference) { ({{ p.reference }}) }@if (p.points) { ({{ p.points }} pts) }</span><span>{{ format.receiptMoney(p.amount) }}</span></div>
          @if (p.method === 'cash' && p.tenderedAmount) {
            <div class="r-row r-muted"><span>Tendered</span><span>{{ format.receiptMoney(p.tenderedAmount) }}</span></div>
          }
        }
        @if (o.changeDue > 0) {
          <div class="r-row r-strong"><span>Change</span><span>{{ format.receiptMoney(o.changeDue) }}</span></div>
        }
        @if (o.balanceDue > 0) {
          <div class="r-row"><span>Paid</span><span>{{ format.receiptMoney(o.paidTotal) }}</span></div>
          <div class="r-row r-strong"><span>Balance due</span><span>{{ format.receiptMoney(o.balanceDue) }}</span></div>
        }
        @if (o.refundedTotal > 0) {
          <div class="r-row"><span>Refunded</span><span>-{{ format.receiptMoney(o.refundedTotal) }}</span></div>
        }
        @if (receipt().showPoints && o.customerId && o.status !== 'PendingSync' && (o.pointsEarned > 0 || o.customerPointsBalance != null)) {
          <div class="r-rule"></div>
          @if (o.pointsEarned > 0) {
            <div class="r-row"><span>Points earned</span><span>{{ o.pointsEarned }}</span></div>
          }
          @if (o.customerPointsBalance != null) {
            <div class="r-row"><span>Points balance</span><span>{{ o.customerPointsBalance }}</span></div>
          }
        }
        <div class="r-rule"></div>
        <div class="r-center">Items: {{ itemCount() }}</div>
        @if (receipt().footerMessage; as footer) { <div class="r-center r-data">{{ footer }}</div> }
      </div>
    }
  `,
})
export class ReceiptComponent implements OnInit {
  readonly format = inject(LocaleFormatService);
  /** The receipt shows the branch's time, also on a till that's offline (zones are kept on the device). */
  readonly zones = inject(TimeZoneService);
  private auth = inject(AuthService);
  private host = inject<ElementRef<HTMLElement>>(ElementRef);
  private receiptSettings = inject(ReceiptSettingsService);
  /** Settings → Receipts (kept on the device, so an offline till prints them too). */
  readonly receipt = this.receiptSettings.settings;

  order = input<SalesOrder | null>(null);

  ngOnInit(): void { this.receiptSettings.ensureLoaded(); }

  readonly tenantName = computed(() => this.auth.user()?.tenantName ?? '');
  readonly itemCount = computed(() => (this.order()?.lines ?? []).reduce((sum, l) => sum + l.quantity, 0));

  /** The line before discounts. */
  gross(line: SalesOrderLine): number {
    return Math.round((line.lineTotal - line.taxAmount + (line.discountAmount ?? 0)) * 100) / 100;
  }

  /** A line's promotion or typed discount. Offline lines have no id yet: theirs point at the variant. */
  lineDiscounts(order: SalesOrder, line: SalesOrderLine): SaleDiscount[] {
    const key = line.id || line.variantId;
    return (order.discounts ?? []).filter(d => d.lineId === key);
  }

  orderDiscount(order: SalesOrder): SaleDiscount | undefined {
    return (order.discounts ?? []).find(d => d.source === 'order');
  }

  /** English, like the rest of the receipt; promotion names and reasons are data. */
  discountLabel(d: SaleDiscount): string {
    const pct = d.kind === 'percent' && d.value != null ? ` ${d.value}%` : '';
    const label = d.source === 'promotion' ? (d.name ?? 'Promotion')
      : d.source === 'order' ? `Sale discount${pct}` : `Discount${pct}`;
    return d.reason ? `${label} (${d.reason})` : label;
  }

  methodLabel(method: PaymentMethodCode): string {
    return RECEIPT_METHOD_LABELS[method] ?? method;
  }

  print(): void {
    const receipt = this.host.nativeElement.querySelector('.receipt-print');
    if (receipt) printReceipt(receipt, 'Receipt');
  }
}
