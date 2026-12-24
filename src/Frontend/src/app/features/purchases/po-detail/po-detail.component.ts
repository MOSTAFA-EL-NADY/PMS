import { LoadErrorComponent } from '../../../shared/components/load-error/load-error.component';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { AuthService } from '../../../core/auth/auth.service';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { PurchaseOrdersApi } from '../../../core/api/purchasing.api';
import { FIELD_LENGTHS, PRICE_SCALE } from '../../../core/config/app-constants';
import { ErrorMessageService } from '../../../core/i18n/error-message.service';
import {
  PAYMENT_STATUS_BADGE, PURCHASE_STATUS_BADGE, PurchaseOrder, PurchaseOrderLine, PurchasePayment,
  ReceivePurchaseOrderRequest, localDate,
} from '../../../core/models/purchasing.models';
import { DialogDirective } from '../../../shared/directives/dialog.directive';
import { LOCALE_PIPES } from '../../../shared/pipes/locale-format.pipes';
import { DirtyGuard, UnsavedHintComponent } from '../../../shared/utils/dirty-guard';
import { uuidv7 } from '../../../shared/utils/uuid';
import { TimeZoneService } from '../../../core/time/time-zone.service';
import { todayIn } from '../../../core/time/zoned-date';
import { round2 } from '../../pos/state/sale-math';
import { NumberStepperComponent } from '../../../shared/components/number-stepper/number-stepper.component';
import { LabelLine, LabelPrintDialogComponent } from '../../../shared/components/label-print/label-print-dialog.component';

interface ReceiveRow {
  line: PurchaseOrderLine;
  quantity: number;
  unitCost: number;
}

type Dialog = 'receive' | 'close' | 'cancel' | 'submit' | 'pay' | 'removePayment' | null;

/** One purchase order: its lines and receipts, and the actions its status allows. */
@Component({
  selector: 'app-po-detail',
  standalone: true,
  imports: [LoadErrorComponent, NumberStepperComponent, LabelPrintDialogComponent, FormsModule, RouterLink, TranslocoDirective, DialogDirective, UnsavedHintComponent, ...LOCALE_PIPES],
  templateUrl: './po-detail.component.html',
  styleUrl: './po-detail.component.scss'
})
export class PoDetailComponent implements OnInit {
  private api = inject(PurchaseOrdersApi);
  private auth = inject(AuthService);
  private errors = inject(ErrorMessageService);
  private transloco = inject(TranslocoService);
  private zones = inject(TimeZoneService);
  private route = inject(ActivatedRoute);

  readonly badge = PURCHASE_STATUS_BADGE;
  readonly paymentBadge = PAYMENT_STATUS_BADGE;
  readonly lengths = FIELD_LENGTHS;
  readonly localDate = localDate;
  readonly costStep = 1 / 10 ** PRICE_SCALE;

  order = signal<PurchaseOrder | null>(null);
  loading = signal(true);
  loadError = signal<string | null>(null);
  /** An action failed outside a dialog (e.g. submit). */
  error = signal<string | null>(null);

  readonly canEdit = computed(() => this.order()?.status === 'Draft');
  readonly canReceive = computed(() => this.auth.can('purchasing.receive') && ['Ordered', 'PartiallyReceived'].includes(this.order()?.status ?? ''));
  readonly canCancel = computed(() => ['Draft', 'Ordered'].includes(this.order()?.status ?? ''));
  readonly canClose = computed(() => this.order()?.status === 'PartiallyReceived');
  readonly remainingUnits = computed(() =>
    (this.order()?.lines ?? []).reduce((sum, l) => sum + l.quantityOrdered - l.quantityReceived, 0));
  /** Units received so far: each can get a shelf label. */
  readonly receivedUnits = computed(() => (this.order()?.lines ?? []).reduce((sum, l) => sum + l.quantityReceived, 0));
  /** The "print labels" dialog is open. */
  printingLabels = signal(false);
  /** One label per unit received, for every line that received something. */
  readonly labelLines = computed<LabelLine[]>(() => (this.order()?.lines ?? [])
    .filter(l => l.quantityReceived > 0)
    .map(l => ({
      id: l.id, name: l.productName, attributes: l.attributes ?? [], sku: l.sku,
      barcode: l.barcode, price: l.sellingPrice, count: l.quantityReceived,
    })));
  /** Sent, not cancelled: money can be paid on it. */
  readonly payable = computed(() => this.order()?.paymentStatus != null);
  /** Supplier payments are the owner's (purchasing.pay); the API checks too. */
  readonly mayPay = this.auth.can('purchasing.pay');
  readonly canPay = computed(() => this.mayPay && this.payable() && (this.order()?.remaining ?? 0) > 0);

  // ---- payment dialog ----
  payAmount: number | null = null;
  payDate = '';
  payNote = '';
  /** Kept across retries of the same payment, so a resend never pays twice. */
  private paymentId = uuidv7();
  /** The payment the remove dialog is about. */
  removing = signal<PurchasePayment | null>(null);

  // ---- dialogs ----
  dialog = signal<Dialog>(null);
  busy = signal(false);
  dialogError = signal<string | null>(null);
  receiveRows = signal<ReceiveRow[]>([]);
  receiveNote = '';
  /** Keeps the receive dialog open on a backdrop click or Escape once quantities, costs or the note changed. */
  readonly receiveGuard = new DirtyGuard(() => ({
    rows: this.receiveRows().map(r => [r.quantity, r.unitCost]), note: this.receiveNote,
  }));
  closeReason = '';
  /** Kept across retries of the same receipt, so a resend never receives twice. */
  private receiptId = uuidv7();

  readonly receiveTotal = computed(() => this.receiveRows().reduce((sum, r) => sum + this.rowTotal(r), 0));
  /** A cost that differs from the order needs a note (`PURCHASE.NOTE_REQUIRED`). */
  readonly noteRequired = computed(() => this.receiveRows().some(r => r.quantity > 0 && r.unitCost !== r.line.unitCost));

  ngOnInit(): void { this.load(); }

  load(): void {
    this.loadError.set(null);
    this.loading.set(true);
    const id = this.route.snapshot.paramMap.get('id')!;
    this.api.get(id).subscribe({
      next: po => { this.order.set(po); this.loading.set(false); },
      error: e => { this.loadError.set(this.errors.message(e)); this.loading.set(false); },
    });
  }

  remaining(l: PurchaseOrderLine): number {
    return l.quantityOrdered - l.quantityReceived;
  }

  rowTotal(r: ReceiveRow): number {
    return round2((r.quantity || 0) * (r.unitCost || 0));
  }

  /** Today at the order's branch: the API refuses a payment dated after it. */
  private branchToday(storeId: string): string {
    return todayIn(this.zones.forStore(storeId));
  }

  /** Opens the payment dialog; `full` fills in everything still to pay. */
  openPayment(full: boolean): void {
    const po = this.order();
    if (!po) return;
    this.paymentId = uuidv7();
    this.payAmount = full ? po.remaining : null;
    this.payDate = this.branchToday(po.storeId);
    this.payNote = '';
    this.dialogError.set(null);
    this.error.set(null);
    this.dialog.set('pay');
  }

  pay(): void {
    const po = this.order();
    if (!po) return;
    const amount = this.payAmount;
    const problem =
      amount === null || typeof amount !== 'number' || Number.isNaN(amount) || amount <= 0 ? 'purchases.payment.errors.amount'
      : round2(amount) !== amount ? 'purchases.payment.errors.decimals'
      : amount > po.remaining ? 'purchases.payment.errors.tooMuch'
      : !this.payDate || this.payDate > this.branchToday(po.storeId) ? 'purchases.payment.errors.date'
      : null;
    if (problem) {
      this.dialogError.set(this.transloco.translate(problem, { remaining: po.remaining }));
      return;
    }
    this.run(this.api.recordPayment(po.id, {
      id: this.paymentId, amount: amount!, paidOn: this.payDate, note: this.payNote.trim() || undefined,
    }));
  }

  askRemove(payment: PurchasePayment): void {
    this.removing.set(payment);
    this.dialogError.set(null);
    this.error.set(null);
    this.dialog.set('removePayment');
  }

  removePayment(): void {
    const po = this.order();
    const payment = this.removing();
    if (po && payment) this.run(this.api.removePayment(po.id, payment.id));
  }

  open(dialog: Exclude<Dialog, null>): void {
    const po = this.order();
    if (!po) return;
    this.dialogError.set(null);
    this.error.set(null);
    if (dialog === 'receive') {
      this.receiptId = uuidv7();
      this.receiveNote = '';
      this.receiveRows.set(po.lines.filter(l => this.remaining(l) > 0)
        .map(line => ({ line, quantity: this.remaining(line), unitCost: line.unitCost })));
      this.receiveGuard.mark();
    }
    if (dialog === 'close') this.closeReason = '';
    this.dialog.set(dialog);
  }

  closeDialog(): void {
    if (this.busy()) return;
    this.dialog.set(null);
  }

  /** Backdrop click or Escape on the receive dialog: closes unless something was changed. */
  dismissReceive(): void { this.receiveGuard.dismiss(() => this.closeDialog()); }

  /** Re-emits the rows after an in-place edit so totals recompute. */
  touch(): void {
    this.receiveRows.update(rows => [...rows]);
  }

  /** Receive nothing of every line, to pick out only what arrived. */
  clearQuantities(): void {
    this.receiveRows.update(rows => rows.map(r => ({ ...r, quantity: 0 })));
  }

  receive(): void {
    const po = this.order();
    if (!po) return;
    const rows = this.receiveRows().filter(r => r.quantity > 0);
    const problem =
      !rows.length ? 'purchases.receive.errors.nothing'
      : rows.some(r => !Number.isInteger(r.quantity) || r.quantity > this.remaining(r.line)) ? 'purchases.receive.errors.quantity'
      : rows.some(r => typeof r.unitCost !== 'number' || Number.isNaN(r.unitCost) || r.unitCost < 0) ? 'purchases.editor.errors.cost'
      : this.noteRequired() && !this.receiveNote.trim() ? 'purchases.receive.errors.noteRequired'
      : null;
    if (problem) { this.dialogError.set(this.transloco.translate(problem)); return; }

    const request: ReceivePurchaseOrderRequest = {
      id: this.receiptId,
      note: this.receiveNote.trim() || undefined,
      lines: rows.map(r => ({ lineId: r.line.id, quantity: r.quantity, unitCost: r.unitCost })),
    };
    this.run(this.api.receive(po.id, request));
  }

  close(): void {
    const po = this.order();
    if (!po) return;
    if (!this.closeReason.trim()) { this.dialogError.set(this.transloco.translate('purchases.closeDialog.reasonRequired')); return; }
    this.run(this.api.close(po.id, this.closeReason.trim()));
  }

  cancel(): void {
    const po = this.order();
    if (po) this.run(this.api.cancel(po.id));
  }

  submit(): void {
    const po = this.order();
    if (po) this.run(this.api.submit(po.id));
  }

  private run(call: ReturnType<PurchaseOrdersApi['get']>): void {
    this.busy.set(true);
    this.dialogError.set(null);
    call.subscribe({
      next: po => { this.busy.set(false); this.order.set(po); this.dialog.set(null); },
      error: e => {
        this.busy.set(false);
        if (e?.status === 409) {
          // Someone else changed the order: show what it looks like now, then they can try again.
          this.dialog.set(null);
          this.error.set(this.errors.message(e));
          this.api.get(this.order()!.id).subscribe({ next: po => this.order.set(po) });
          return;
        }
        this.dialogError.set(this.errors.message(e));
      },
    });
  }
}
