import { Component, OnInit, ViewChild, computed, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { StoresApi } from '../../../core/api/organization.api';
import { AuthService } from '../../../core/auth/auth.service';
import { PosApi } from '../../../core/api/pos.api';
import { ReturnsApi } from '../../../core/api/returns.api';
import { FIELD_LENGTHS } from '../../../core/config/app-constants';
import { ErrorMessageService } from '../../../core/i18n/error-message.service';
import { Store } from '../../../core/models/inventory.models';
import { MONEY_METHODS, PaymentMethodCode, acceptedMoneyMethods, SalesOrder, SalesOrderLine } from '../../../core/models/pos.models';
import {
  RESTOCKABLE_CONDITIONS, RETURN_CONDITIONS, RETURN_REASONS, ReturnConditionCode, ReturnReasonCode, SalesReturn,
} from '../../../core/models/return.models';
import { ConnectivityService } from '../../../core/offline/connectivity.service';
import { DialogDirective } from '../../../shared/directives/dialog.directive';
import { LOCALE_PIPES } from '../../../shared/pipes/locale-format.pipes';
import { uuidv7 } from '../../../shared/utils/uuid';
import { radioKeyStep } from '../../pos/radio-keys';
import { round2 } from '../../pos/state/sale-math';
import { refundPreview, returnable } from '../return-math';
import { ReturnSlipComponent } from '../return-slip/return-slip.component';
import { NumberStepperComponent } from '../../../shared/components/number-stepper/number-stepper.component';
import { TimeZoneService } from '../../../core/time/time-zone.service';

type Step = 'find' | 'items' | 'refund' | 'done';

/** What the cashier picked for one sale line. */
interface LineChoice {
  line: SalesOrderLine;
  quantity: number;
  condition: ReturnConditionCode;
  restock: boolean;
}


/**
 * Takes items back against a sale: find the sale (by store + receipt number, or handed in from
 * sales history), pick lines, quantities and condition, then reason and refund method. The
 * server works out the refund; the amounts shown before confirming are a preview. Needs a
 * connection — returns are not queued offline.
 */
@Component({
  selector: 'app-return-wizard',
  standalone: true,
  imports: [NumberStepperComponent, FormsModule, TranslocoDirective, ReturnSlipComponent, DialogDirective, ...LOCALE_PIPES],
  templateUrl: './return-wizard.component.html',
  styleUrl: './return-wizard.component.scss',
})
export class ReturnWizardComponent implements OnInit {
  private posApi = inject(PosApi);
  private returnsApi = inject(ReturnsApi);
  private storesApi = inject(StoresApi);
  private auth = inject(AuthService);
  private errors = inject(ErrorMessageService);
  private transloco = inject(TranslocoService);
  readonly connectivity = inject(ConnectivityService);
  readonly zones = inject(TimeZoneService);

  @ViewChild(ReturnSlipComponent) private slip?: ReturnSlipComponent;

  /** A sale to start from (sales history); without it the wizard opens on the search step. */
  order = input<SalesOrder | null>(null);
  closed = output<void>();
  completed = output<SalesReturn>();

  readonly reasons = RETURN_REASONS;
  readonly conditions = RETURN_CONDITIONS;
  /** Refund methods the business takes (Settings → Payment methods); all until they've loaded. */
  methods: PaymentMethodCode[] = acceptedMoneyMethods();
  readonly fieldLengths = FIELD_LENGTHS;

  step = signal<Step>('find');
  stores = signal<Store[]>([]);
  /** Where the goods come back: a cashier takes returns at their own branch only (the API refuses any other). */
  readonly returnStores = computed(() => {
    const bound = this.auth.boundStoreId();
    return bound ? this.stores().filter(s => s.id === bound) : this.stores();
  });
  sale = signal<SalesOrder | null>(null);
  choices = signal<LineChoice[]>([]);
  busy = signal(false);
  error = signal<string | null>(null);
  result = signal<SalesReturn | null>(null);

  // find
  findStoreId = '';
  receiptNumber = '';
  // refund
  reason: ReturnReasonCode | '' = '';
  note = '';
  refundMethod: PaymentMethodCode = 'cash';
  returnStoreId = '';

  /** Created once, so retrying after a network error never refunds twice. */
  private returnId = uuidv7();

  readonly picked = computed(() => this.choices().filter(c => c.quantity > 0));
  readonly refundTotal = computed(() => round2(this.picked().reduce((sum, c) => sum + refundPreview(c.line, c.quantity), 0)));
  readonly itemCount = computed(() => this.picked().reduce((sum, c) => sum + c.quantity, 0));

  ngOnInit(): void {
    // Without the settings every method stays offered and the server decides.
    this.posApi.settings().subscribe({
      next: s => {
        this.methods = acceptedMoneyMethods(s);
        if (!this.methods.includes(this.refundMethod)) this.refundMethod = 'cash';
      },
      error: () => undefined,
    });
    this.storesApi.list().subscribe({
      next: stores => {
        this.stores.set(stores);
        // A cashier starts at their own branch: the receipt they hold is most likely from there, and
        // receipt numbers repeat per branch, so another branch's #42 is another sale (regression B07).
        const own = stores.find(st => st.id === this.auth.boundStoreId())?.id;
        this.findStoreId ||= own ?? stores[0]?.id ?? '';
        this.returnStoreId ||= this.returnStores()[0]?.id ?? '';
      },
    });
    const order = this.order();
    if (order) this.useSale(order);
  }

  returnable(line: SalesOrderLine): number { return returnable(line); }
  preview(choice: LineChoice): number { return refundPreview(choice.line, choice.quantity); }

  find(): void {
    const number = this.receiptNumber.trim().replace(/^#/, '');
    if (!this.findStoreId || !/^\d+$/.test(number)) {
      this.error.set(this.transloco.translate('returns.wizard.receiptRequired'));
      return;
    }
    this.busy.set(true);
    this.error.set(null);
    this.posApi.orders({ storeId: this.findStoreId, search: '#' + number, pageSize: 1 }).subscribe({
      next: page => {
        const hit = page.items[0];
        if (!hit) {
          this.busy.set(false);
          this.error.set(this.transloco.translate('returns.wizard.saleNotFound', { number }));
          return;
        }
        this.posApi.order(hit.id).subscribe({
          next: order => { this.busy.set(false); this.useSale(order); },
          error: e => { this.busy.set(false); this.error.set(this.errors.message(e)); },
        });
      },
      error: e => { this.busy.set(false); this.error.set(this.errors.message(e)); },
    });
  }

  /** Back to the search step (only when the wizard wasn't opened on a given sale). */
  findAnother(): void {
    this.sale.set(null);
    this.choices.set([]);
    this.error.set(null);
    this.step.set('find');
  }

  /**
   * Clamps what was typed to 0…returnable. The clamped value is written back to the box: when it
   * equals the model already there, Angular sees no change and would leave e.g. "5" showing while 3 is used.
   */
  setQuantity(choice: LineChoice, value: number | null): void {
    const max = returnable(choice.line);
    const quantity = Math.min(max, Math.max(0, Math.floor(Number(value) || 0)));
    this.patch(choice, { quantity });
  }

  setCondition(choice: LineChoice, condition: ReturnConditionCode): void {
    this.patch(choice, { condition, restock: RESTOCKABLE_CONDITIONS.includes(condition) });
  }

  setRestock(choice: LineChoice, restock: boolean): void {
    this.patch(choice, { restock });
  }

  /** Every line that can still come back, at its full remaining quantity. */
  returnAll(): void {
    this.choices.update(list => list.map(c => ({ ...c, quantity: returnable(c.line) })));
  }

  toRefund(): void {
    if (!this.picked().length) {
      this.error.set(this.transloco.translate('returns.wizard.selectItems'));
      return;
    }
    this.error.set(null);
    this.step.set('refund');
  }

  backToItems(): void {
    this.error.set(null);
    this.step.set('items');
  }

  confirm(): void {
    const sale = this.sale();
    if (!sale || this.busy()) return;
    if (!this.reason) {
      this.error.set(this.transloco.translate('returns.wizard.reasonRequired'));
      return;
    }
    this.busy.set(true);
    this.error.set(null);
    this.returnsApi.create({
      id: this.returnId,
      orderId: sale.id,
      storeId: this.returnStoreId || sale.storeId,
      reason: this.reason,
      note: this.note.trim() || undefined,
      refundMethod: this.refundMethod,
      lines: this.picked().map(c => ({
        orderLineId: c.line.id, quantity: c.quantity, condition: c.condition, restock: c.restock,
      })),
    }).subscribe({
      next: created => {
        this.busy.set(false);
        this.result.set(created);
        this.step.set('done');
        this.completed.emit(created);
      },
      error: e => { this.busy.set(false); this.error.set(this.errors.message(e)); },
    });
  }

  print(): void {
    this.slip?.print();
  }

  close(): void {
    if (!this.busy()) this.closed.emit();
  }

  /** Backdrop click: closes only where nothing would be lost (before a sale is picked, or once done). */
  closeFromBackdrop(): void {
    const step = this.step();
    if (step === 'find' || step === 'done') this.close();
  }

  /** Arrow keys move between refund methods (a radio group with one tab stop). */
  onMethodKey(event: KeyboardEvent, index: number): void {
    const next = radioKeyStep(event, index, this.methods.length);
    if (next !== null) this.refundMethod = this.methods[next];
  }

  private useSale(order: SalesOrder): void {
    this.sale.set(order);
    this.error.set(null);
    if (!order.returnableUntil) {
      this.error.set(this.transloco.translate('returns.wizard.notReturnable'));
      this.choices.set([]);
      this.step.set('items');
      return;
    }
    this.choices.set(order.lines.map(line => ({ line, quantity: 0, condition: 'good', restock: true })));
    // Money goes back the way most of it came in (points are never a refund method — the server
    // gives points back on its own); stock goes back where the sale was made.
    const main = order.payments.filter(p => MONEY_METHODS.includes(p.method)).sort((a, b) => b.amount - a.amount)[0];
    // …unless the business no longer takes it: then cash.
    this.refundMethod = main && this.methods.includes(main.method) ? main.method : 'cash';
    this.returnStoreId = this.auth.boundStoreId() ?? order.storeId;
    this.step.set('items');
  }

  /** By line id, not object identity: the template's row may still be a copy an earlier change replaced. */
  private patch(choice: LineChoice, change: Partial<LineChoice>): void {
    this.choices.update(list => list.map(c => (c.line.id === choice.line.id ? { ...c, ...change } : c)));
  }
}
