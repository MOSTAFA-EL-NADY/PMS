import { AfterViewInit, Component, DestroyRef, ElementRef, HostListener, OnInit, ViewChild, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { Subject, catchError, debounceTime, distinctUntilChanged, of, switchMap, throwError } from 'rxjs';
import { ApiRequestError } from '../../core/api/api.service';
import { CategoriesApi } from '../../core/api/catalog.api';
import { StoresApi } from '../../core/api/organization.api';
import { PosApi, TaxRateApi } from '../../core/api/pos.api';
import { AuthService } from '../../core/auth/auth.service';
import { ErrorMessageService } from '../../core/i18n/error-message.service';
import { LocaleFormatService } from '../../core/i18n/locale-format.service';
import { Store } from '../../core/models/inventory.models';
import { CheckoutPaymentRequest, CheckoutRequest, PaymentMethodCode, PosItem, SalesOrder } from '../../core/models/pos.models';
import { LOCALE_PIPES } from '../../shared/pipes/locale-format.pipes';
import { environment } from '../../../environments/environment';
import { ReceiptComponent } from './receipt/receipt.component';
import { CartStore } from './state/cart.store';
import { round2 } from './state/sale-math';
import { FIELD_LENGTHS, POS_QUICK_CASH_MAX_BUTTONS, POS_QUICK_CASH_STEPS, UI_TIMINGS } from '../../core/config/app-constants';

const ALL = 'All';

@Component({
  selector: 'app-pos',
  standalone: true,
  imports: [FormsModule, TranslocoDirective, ReceiptComponent, ...LOCALE_PIPES],
  templateUrl: './pos.component.html',
  styleUrl: './pos.component.scss'
})
export class PosComponent implements OnInit, AfterViewInit {
  readonly cart = inject(CartStore);
  private posApi = inject(PosApi);
  private taxRateApi = inject(TaxRateApi);
  private storesApi = inject(StoresApi);
  private categoriesApi = inject(CategoriesApi);
  private auth = inject(AuthService);
  private errors = inject(ErrorMessageService);
  private transloco = inject(TranslocoService);
  private format = inject(LocaleFormatService);
  private destroyRef = inject(DestroyRef);

  @ViewChild('scanInput') private scanInput?: ElementRef<HTMLInputElement>;
  @ViewChild(ReceiptComponent) private receipt?: ReceiptComponent;

  readonly paymentMethods: PaymentMethodCode[] = ['cash', 'card', 'wallet'];
  readonly fieldLengths = FIELD_LENGTHS;

  stores = signal<Store[]>([]);
  categories = signal<string[]>([ALL]);
  activeCategory = signal(ALL);
  items = signal<PosItem[]>([]);
  loadingItems = signal(false);
  itemsError = signal<string | null>(null);
  /** Transient message under the scan bar (scan misses, stock caps). */
  notice = signal<string | null>(null);
  /** Narrow screens: the sale is a drawer. */
  saleOpen = signal(false);
  /** The line that just received an item — flashes once so a scan visibly lands. */
  justAdded = signal<string | null>(null);
  private justAddedTimer?: ReturnType<typeof setTimeout>;

  /** Quantity of each variant already in the sale, for the tile markers. */
  private cartQuantities = computed(() => new Map(this.cart.lines().map(l => [l.variantId, l.quantity])));

  query = '';
  private search$ = new Subject<void>();
  private noticeTimer?: ReturnType<typeof setTimeout>;

  // ---- payment ----
  // A sale can be split across tenders: each partial payment is "added" to `payments`, and the
  // entry being typed pays the rest. With no partials it's the familiar single-tender flow.
  showPayment = signal(false);
  method = signal<PaymentMethodCode>('cash');
  /** Payments already added towards the total (split tender). */
  payments = signal<CheckoutPaymentRequest[]>([]);
  /** Cash handed over for the current entry. */
  tendered: number | null = null;
  /** Card/wallet amount for the current entry; empty means "the rest". */
  amount: number | null = null;
  reference = '';
  completing = signal(false);
  paymentError = signal<string | null>(null);
  lastOrder = signal<SalesOrder | null>(null);

  get currencySymbol(): string { return this.format.currencySymbol; }

  get remaining(): number {
    return round2(this.cart.total() - this.payments().reduce((sum, p) => sum + p.amount, 0));
  }

  /** What the current entry applies to the sale (never more than what's left). */
  get entryAmount(): number {
    const offered = this.method() === 'cash' ? this.tendered ?? 0 : this.amount ?? this.remaining;
    return round2(Math.max(0, Math.min(offered, this.remaining)));
  }

  get change(): number {
    return this.method() === 'cash' && this.tendered ? round2(Math.max(0, this.tendered - this.remaining)) : 0;
  }

  /** The entry covers only part of what's left: it can be added and another tender takes the rest. */
  get canAddPayment(): boolean {
    return !this.completing() && this.entryAmount > 0 && this.entryAmount < this.remaining;
  }

  get canComplete(): boolean {
    if (this.completing() || this.cart.isEmpty()) return false;
    return this.remaining <= 0 || this.entryAmount >= this.remaining;
  }

  ngOnInit(): void {
    this.taxRateApi.getDefault().subscribe({ next: rate => this.cart.setTaxRate(rate?.ratePercent ?? 0) });
    this.categoriesApi.list().subscribe({ next: cats => this.categories.set([ALL, ...cats.map(c => c.name)]) });

    this.search$.pipe(
      debounceTime(UI_TIMINGS.posSearchDebounceMs),
      switchMap(() => {
        const storeId = this.cart.storeId();
        if (!storeId) return of(null);
        this.loadingItems.set(true);
        this.itemsError.set(null);
        const category = this.activeCategory();
        return this.posApi.items(storeId, {
          search: this.query.trim() || undefined,
          category: category === ALL ? undefined : category,
        }).pipe(catchError(e => { this.itemsError.set(this.errors.message(e)); return of(null); }));
      }),
      takeUntilDestroyed(this.destroyRef),
    ).subscribe(page => {
      this.loadingItems.set(false);
      if (page) this.items.set(page.items);
    });

    this.storesApi.list().subscribe({
      next: stores => {
        this.stores.set(stores);
        const current = this.cart.storeId();
        if (!stores.some(s => s.id === current)) {
          const preferred = stores.find(s => s.id === this.auth.user()?.storeId)
            ?? stores.find(s => !s.isWarehouse) ?? stores[0];
          if (preferred) this.cart.selectStore(preferred.id);
        }
        this.refreshItems();
      },
      error: e => this.itemsError.set(this.errors.message(e)),
    });
  }

  /** The scan bar is focused whenever the POS opens (autofocus only fires on full page loads). */
  ngAfterViewInit(): void {
    this.focusScan();
  }

  selectStore(storeId: string): void {
    this.cart.selectStore(storeId);
    this.refreshItems();
  }

  setCategory(category: string): void {
    this.activeCategory.set(category);
    this.refreshItems();
  }

  onQueryChange(): void {
    this.refreshItems();
  }

  /** Enter in the scan bar: exact barcode / SKU lookup (what a wedge scanner sends). */
  scan(): void {
    const code = this.query.trim();
    const storeId = this.cart.storeId();
    if (!code || !storeId) return;
    // Clear at once: a scanner sends codes back to back, and the next one must not land on this one.
    this.query = '';
    this.refreshItems();
    this.posApi.scan(storeId, code).subscribe({
      next: item => { if (!this.addToCart(item)) this.restoreScan(code); },
      error: e => { this.flash(this.errors.message(e)); this.restoreScan(code); },
    });
  }

  addToCart(item: PosItem): boolean {
    if (item.onHand <= 0 || !this.cart.add(item)) {
      this.flash(this.transloco.translate('pos.notEnoughStock', { sku: item.sku, onHand: item.onHand }));
      return false;
    }
    this.markAdded(item.variantId);
    this.focusScan();
    return true;
  }

  inCart(variantId: string): number {
    return this.cartQuantities().get(variantId) ?? 0;
  }

  changeQuantity(variantId: string, delta: number): void {
    if (this.cart.changeQuantity(variantId, delta)) {
      if (delta > 0) this.markAdded(variantId);
    } else {
      const line = this.cart.lines().find(l => l.variantId === variantId);
      if (line) this.flash(this.transloco.translate('pos.notEnoughStock', { sku: line.sku, onHand: line.onHand }));
    }
  }

  voidCart(): void {
    this.cart.clear();
    this.focusScan();
  }

  @HostListener('document:keydown', ['$event'])
  onKeydown(event: KeyboardEvent): void {
    if (event.key === 'F4') { event.preventDefault(); this.openPayment(); }
    if (event.key === 'Escape') {
      if (this.showPayment() && !this.completing()) this.closePayment();
      else if (this.saleOpen()) this.saleOpen.set(false);
    }
  }

  openPayment(): void {
    if (this.cart.isEmpty() || this.showPayment()) return;
    this.saleOpen.set(false);
    this.payments.set([]);
    this.resetEntry();
    this.paymentError.set(null);
    this.lastOrder.set(null);
    this.showPayment.set(true);
  }

  selectMethod(method: PaymentMethodCode): void {
    this.method.set(method);
    this.paymentError.set(null);
  }

  /** Adds the current entry as a partial payment; the next tender pays the rest. */
  addPayment(): void {
    if (!this.canAddPayment) return;
    this.payments.update(list => [...list, this.entryPayment(this.entryAmount)]);
    this.resetEntry();
  }

  removePayment(index: number): void {
    this.payments.update(list => list.filter((_, i) => i !== index));
    this.paymentError.set(null);
  }

  closePayment(): void {
    this.showPayment.set(false);
    this.focusScan();
  }

  quickAmounts(): number[] {
    const total = this.remaining;
    return [...new Set(POS_QUICK_CASH_STEPS.map(step => Math.ceil(total / step) * step))]
      .filter(a => a >= total).slice(0, POS_QUICK_CASH_MAX_BUTTONS);
  }

  complete(): void {
    const storeId = this.cart.storeId();
    if (!this.canComplete || !storeId) return;

    const remaining = this.remaining;
    const request: CheckoutRequest = {
      id: this.cart.orderId(),
      storeId,
      lines: this.cart.lines().map(l => ({ variantId: l.variantId, quantity: l.quantity })),
      payments: remaining > 0 ? [...this.payments(), this.entryPayment(remaining)] : this.payments(),
    };

    this.completing.set(true);
    this.paymentError.set(null);
    this.posApi.checkout(request).pipe(
      // Another till touched the same stock (409): retry once with the SAME order id —
      // checkout is idempotent on it, so this can never sell twice.
      catchError(e => e instanceof ApiRequestError && e.status === 409
        ? this.posApi.checkout(request)
        : throwError(() => e)),
    ).subscribe({
      next: order => {
        this.completing.set(false);
        this.lastOrder.set(order);
        this.cart.completeSale();
        this.refreshItems();
      },
      error: e => {
        this.completing.set(false);
        this.paymentError.set(this.errors.message(e));
      },
    });
  }

  printReceipt(): void {
    this.receipt?.print();
  }

  newTransaction(): void {
    this.lastOrder.set(null);
    this.showPayment.set(false);
    this.focusScan();
  }

  /** Stored media URLs are root-relative; resolve them against the API origin. */
  mediaUrl(url: string): string {
    return `${environment.mediaBaseUrl}${url}`;
  }

  attributeText(values: Record<string, string>): string {
    return Object.values(values).join(' / ');
  }

  /** The current entry as a payment of `amount`. Cash keeps what was handed over, for the change. */
  private entryPayment(amount: number): CheckoutPaymentRequest {
    const method = this.method();
    return method === 'cash'
      ? { method, amount, tenderedAmount: Math.max(amount, this.tendered ?? amount) }
      : { method, amount, reference: this.reference.trim() || undefined };
  }

  private resetEntry(): void {
    this.method.set('cash');
    this.tendered = null;
    this.amount = null;
    this.reference = '';
  }

  private markAdded(variantId: string): void {
    this.justAdded.set(variantId);
    clearTimeout(this.justAddedTimer);
    this.justAddedTimer = setTimeout(() => this.justAdded.set(null), UI_TIMINGS.addedHighlightMs);
  }

  private refreshItems(): void {
    this.search$.next();
  }

  /** A scan that added nothing goes back in the bar for the cashier to see — unless they've moved on. */
  private restoreScan(code: string): void {
    if (this.query) return;
    this.query = code;
    this.refreshItems();
  }

  private flash(message: string): void {
    this.notice.set(message);
    clearTimeout(this.noticeTimer);
    this.noticeTimer = setTimeout(() => this.notice.set(null), UI_TIMINGS.noticeMs);
  }

  private focusScan(): void {
    setTimeout(() => this.scanInput?.nativeElement.focus());
  }
}
