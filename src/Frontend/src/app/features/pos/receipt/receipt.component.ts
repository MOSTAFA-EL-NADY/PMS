import { Component, ElementRef, computed, inject, input } from '@angular/core';
import { AuthService } from '../../../core/auth/auth.service';
import { LocaleFormatService } from '../../../core/i18n/locale-format.service';
import { PaymentMethodCode, SalesOrder } from '../../../core/models/pos.models';
import { UI_TIMINGS } from '../../../core/config/app-constants';

/**
 * The printed receipt. Printed receipts are English-only by product decision, so this is the one
 * template whose labels are not translation keys: it never shows on screen (the host is hidden)
 * and it is marked `lang="en" dir="ltr"`. Product and store names are data and print as entered.
 *
 * `print()` copies the receipt into a throwaway iframe with its own light, 80 mm stylesheet, so
 * the printout is independent of the dark app theme, the RTL page and whatever dialog is open.
 */
const METHOD_LABELS: Record<PaymentMethodCode, string> = { cash: 'Cash', card: 'Card', wallet: 'Wallet' };

const PRINT_CSS = `
  @page { size: 80mm auto; margin: 4mm; }
  * { box-sizing: border-box; }
  body { margin: 0; font: 12px/1.45 'Courier New', monospace; color: #000; background: #fff; }
  .receipt-print { width: 72mm; }
  .r-center { text-align: center; }
  .r-strong { font-weight: 700; }
  .r-total { font-size: 14px; }
  .r-muted { color: #333; }
  .r-rule { border-top: 1px dashed #000; margin: 6px 0; }
  .r-row { display: flex; justify-content: space-between; gap: 8px; }
  .r-row > span:last-child { text-align: right; white-space: nowrap; }
  .r-line { margin-bottom: 4px; }
  .r-data { unicode-bidi: plaintext; overflow-wrap: anywhere; }
`;

@Component({
  selector: 'app-receipt',
  standalone: true,
  styles: [':host { display: none; }'],
  template: `
    @if (order(); as o) {
      <div class="receipt-print" lang="en" dir="ltr">
        <div class="r-center r-strong">{{ tenantName() }}</div>
        <div class="r-center">{{ o.store }}</div>
        <div class="r-rule"></div>
        @if (o.status === 'PendingSync') {
          <div class="r-row"><span>Offline ref</span><span>{{ o.number }}</span></div>
        } @else {
          <div class="r-row"><span>Receipt</span><span>#{{ o.number }}</span></div>
        }
        <div class="r-row"><span>Date</span><span>{{ format.receiptDate(o.transactionDateTime) }}</span></div>
        <div class="r-row"><span>Cashier</span><span>{{ o.cashier }}</span></div>
        @if (o.status === 'PendingSync') {
          <div class="r-center r-strong">*** OFFLINE SALE ***</div>
          <div class="r-center r-muted">Receipt number assigned on sync</div>
        }
        @if (o.status === 'Voided') {
          <div class="r-rule"></div>
          <div class="r-center r-strong">*** VOIDED ***</div>
          @if (o.voidedAt) { <div class="r-row"><span>Voided</span><span>{{ format.receiptDate(o.voidedAt) }}</span></div> }
          @if (o.voidReason) { <div class="r-row"><span>Reason</span><span class="r-data">{{ o.voidReason }}</span></div> }
        }
        <div class="r-rule"></div>
        @for (line of o.lines; track line.variantId) {
          <div class="r-line">
            <div class="r-data">{{ line.productName }}</div>
            <div class="r-row r-muted">
              <span>{{ line.sku }} · {{ line.quantity }} x {{ format.receiptMoney(line.unitPrice) }}</span>
              <span>{{ format.receiptMoney(line.lineTotal - line.taxAmount) }}</span>
            </div>
          </div>
        }
        <div class="r-rule"></div>
        <div class="r-row"><span>Subtotal</span><span>{{ format.receiptMoney(o.subTotal) }}</span></div>
        @if (o.discountTotal > 0) {
          <div class="r-row"><span>Discount</span><span>-{{ format.receiptMoney(o.discountTotal) }}</span></div>
        }
        @if (o.taxTotal > 0) {
          <div class="r-row"><span>Tax</span><span>{{ format.receiptMoney(o.taxTotal) }}</span></div>
        }
        <div class="r-row r-strong r-total"><span>TOTAL</span><span>{{ format.receiptMoney(o.totalAmount) }}</span></div>
        <div class="r-rule"></div>
        @for (p of o.payments; track $index) {
          <div class="r-row"><span>{{ methodLabel(p.method) }}@if (p.reference) { ({{ p.reference }}) }</span><span>{{ format.receiptMoney(p.amount) }}</span></div>
          @if (p.method === 'cash' && p.tenderedAmount) {
            <div class="r-row r-muted"><span>Tendered</span><span>{{ format.receiptMoney(p.tenderedAmount) }}</span></div>
          }
        }
        @if (o.changeDue > 0) {
          <div class="r-row r-strong"><span>Change</span><span>{{ format.receiptMoney(o.changeDue) }}</span></div>
        }
        <div class="r-rule"></div>
        <div class="r-center">Items: {{ itemCount() }}</div>
        <div class="r-center">Thank you for your purchase!</div>
      </div>
    }
  `,
})
export class ReceiptComponent {
  readonly format = inject(LocaleFormatService);
  private auth = inject(AuthService);
  private host = inject<ElementRef<HTMLElement>>(ElementRef);

  order = input<SalesOrder | null>(null);

  readonly tenantName = computed(() => this.auth.user()?.tenantName ?? '');
  readonly itemCount = computed(() => (this.order()?.lines ?? []).reduce((sum, l) => sum + l.quantity, 0));

  methodLabel(method: PaymentMethodCode): string {
    return METHOD_LABELS[method] ?? method;
  }

  print(): void {
    const receipt = this.host.nativeElement.querySelector('.receipt-print');
    if (!receipt) return;

    const frame = document.createElement('iframe');
    frame.setAttribute('aria-hidden', 'true');
    frame.style.cssText = 'position:fixed;width:0;height:0;border:0;inset-inline-start:-9999px';
    document.body.appendChild(frame);

    const doc = frame.contentDocument!;
    doc.open();
    doc.write(`<!doctype html><html lang="en" dir="ltr"><head><meta charset="utf-8"><title>Receipt</title>`
      + `<style>${PRINT_CSS}</style></head><body>${receipt.outerHTML}</body></html>`);
    doc.close();

    const win = frame.contentWindow!;
    win.addEventListener('afterprint', () => frame.remove(), { once: true });
    win.focus();
    win.print();
    // Browsers that don't fire afterprint for iframes: clean up once printing has surely started.
    setTimeout(() => frame.isConnected && frame.remove(), UI_TIMINGS.printFrameCleanupMs);
  }
}
