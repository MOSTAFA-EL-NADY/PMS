import { AfterViewInit, Component, DestroyRef, ElementRef, HostListener, OnInit, ViewChild, computed, effect, inject, signal, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { Observable, Subject, catchError, debounceTime, from, map, of, switchMap, throwError, timer } from 'rxjs';
import { ApiRequestError } from '../../core/api/api.service';
import { CategoriesApi } from '../../core/api/catalog.api';
import { StoresApi } from '../../core/api/organization.api';
import { PosApi, TaxRateApi } from '../../core/api/pos.api';
import { LoyaltySettingsApi } from '../../core/api/customers.api';
import { PromotionsApi } from '../../core/api/promotions.api';
import { PosPromotion } from '../../core/models/pricing.models';
import { AuthService } from '../../core/auth/auth.service';
import { ErrorMessageService } from '../../core/i18n/error-message.service';
import { LocaleFormatService } from '../../core/i18n/locale-format.service';
import { Store } from '../../core/models/inventory.models';
import { CheckoutPaymentRequest, CheckoutRequest, PaymentMethodCode, acceptedMoneyMethods, PosItem, SalesOrder, TaxRate } from '../../core/models/pos.models';
import { ConnectivityService } from '../../core/offline/connectivity.service';
import { OfflineSale, OfflineSalesService } from '../../core/offline/offline-sales.service';
import { LOCALE_PIPES } from '../../shared/pipes/locale-format.pipes';
import { MediaSrcPipe } from '../../shared/pipes/media-src.pipe';
import { AsyncPipe } from '@angular/common';
import { offlineOrder } from './offline/offline-order';
import { OfflineQueueDialogComponent } from './offline/offline-queue-dialog.component';
import { PosOfflineCatalog } from './offline/pos-offline-catalog.service';
import { ReceiptComponent } from './receipt/receipt.component';
import { CustomerPickerComponent } from './customer/customer-picker.component';
import { SaleCustomerComponent } from './customer/sale-customer.component';
import { CartCustomer, CartLine, CartSnapshot, CartStore } from './state/cart.store';
import { parseMultipliedScan } from './scan-multiplier';
import { ManualDiscount } from './state/pricing-engine';
import { DiscountDialogComponent } from './discount/discount-dialog.component';
import { DialogDirective } from '../../shared/directives/dialog.directive';
import { radioKeyStep } from './radio-keys';
import { round2 } from './state/sale-math';
import { FIELD_LENGTHS, FLOAT_TOLERANCE, POS, PRICING_LIMITS, UI_TIMINGS } from '../../core/config/app-constants';

const ALL = 'All';

/** Where the sale becomes a drawer — mirrors the `max-width: 1100px` breakpoint in pos.component.scss. */
const DRAWER_QUERY = '(max-width: 1100px)';

/** The request never reached the server (offline, or the API is down). */
const isNetworkError = (e: unknown) => e instanceof ApiRequestError && e.status === 0;

/** A random wait within `POS.checkoutRetryDelayMs`, so two tills that clashed retry apart. */
function checkoutRetryDelay(): number {
  const { min, max } = POS.checkoutRetryDelayMs;
  return min + Math.floor(Math.random() * (max - min));
}

@Component({
  selector: 'app-pos',
  standalone: true,
  imports: [FormsModule, TranslocoDirective, ReceiptComponent, OfflineQueueDialogComponent, CustomerPickerComponent, SaleCustomerComponent, DiscountDialogComponent, DialogDirective, MediaSrcPipe, AsyncPipe, ...LOCALE_PIPES],
  templateUrl: './pos.component.html',
  styleUrls: ['./pos.component.scss', './pos-payment.scss', './pos-discounts.scss', './pos-points.scss', './pos-a11y.scss', './pos-shortcuts.scss', './pos-below-cost.scss']
})
export class PosComponent implements OnInit, AfterViewInit {
  readonly cart = inject(CartStore);
  private posApi = inject(PosApi);
  private taxRateApi = inject(TaxRateApi);
  private loyaltySettingsApi = inject(LoyaltySettingsApi);
  private promotionsApi = inject(PromotionsApi);
  private storesApi = inject(StoresApi);
  private categoriesApi = inject(CategoriesApi);
  private auth = inject(AuthService);
  private errors = inject(ErrorMessageService);
  private transloco = inject(TranslocoService);
  private format = inject(LocaleFormatService);
  private destroyRef = inject(DestroyRef);
  readonly connectivity = inject(ConnectivityService);
  readonly offlineSales = inject(OfflineSalesService);
  private offlineCatalog = inject(PosOfflineCatalog);
  private host = inject<ElementRef<HTMLElement>>(ElementRef);

  @ViewChild('scanInput') private scanInput?: ElementRef<HTMLInputElement>;
  @ViewChild(ReceiptComponent) private receipt?: ReceiptComponent;

  /** The money tenders the business takes (Settings → Payment methods; kept for offline). */
  private moneyMethods = signal<PaymentMethodCode[]>(acceptedMoneyMethods());

  /** Money tenders, plus points while the sale has a customer, the till is online and none were spent yet. */
  get paymentMethods(): readonly PaymentMethodCode[] {
    return this.canOfferPoints ? [...this.moneyMethods(), 'points'] : this.moneyMethods();
  }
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
  /** The sale "Clear sale" just emptied, while it can still be undone (`POS.undoClearMs`). */
  clearedSale = signal<CartSnapshot | null>(null);
  private undoTimer?: ReturnType<typeof setTimeout>;

  /** Quantity of each variant already in the sale, for the tile markers. */
  private cartQuantities = computed(() => new Map(this.cart.lines().map(l => [l.variantId, l.quantity])));

  query = '';
  private search$ = new Subject<void>();
  private noticeTimer?: ReturnType<typeof setTimeout>;

  // ---- payment ----
  // One money tender pays the sale. Points, when the customer spends some, are "added" to `payments`
  // first and the money entry pays the rest. A money entry below what's left is a partial payment:
  // the customer (who must be on the sale) owes the rest, collected later from Sales.
  showPayment = signal(false);
  method = signal<PaymentMethodCode>('cash');
  /** Points already spent towards the total. */
  payments = signal<CheckoutPaymentRequest[]>([]);
  /** Cash handed over for the current entry. */
  tendered: number | null = null;
  /** Card/wallet amount for the current entry; empty means "the rest". */
  amount: number | null = null;
  reference = '';
  /** Points the customer spends in the current entry. */
  points: number | null = null;
  completing = signal(false);
  paymentError = signal<string | null>(null);
  lastOrder = signal<SalesOrder | null>(null);
  /** The tenant tax rate's id, sent with offline sales. */
  private taxRateId: string | null = null;

  // ---- offline ----
  /** The dialog listing sales waiting on this device. */
  showQueue = signal(false);
  /** The dialog that attaches a customer to the sale. */
  showCustomerPicker = signal(false);
  /** The discount being typed: on a line (its variant id) or on the whole sale (`order`). */
  discountTarget = signal<{ line: CartLine | null } | null>(null);
  /** Typing a discount needs `pos.discount.manual`; the API refuses it otherwise. */
  readonly canDiscount = this.auth.can('pos.discount.manual');
  /** The tenant's manual discount limit (Settings → Discounts), read online and kept for offline. */
  private maxManualDiscountPercent = signal<number>(PRICING_LIMITS.defaultMaxManualDiscountPercent);
  /** The limit this user's discounts are held to; null with `pos.discount.unlimited`. */
  readonly discountLimit = computed(() => this.auth.can('pos.discount.unlimited') ? null : this.maxManualDiscountPercent());
  /** Synced sales already announced (or synced before this screen opened). */
  private syncedSeen = this.offlineSales.synced().length;

  constructor() {
    // Going offline or back online switches where the grid comes from.
    effect(() => {
      this.connectivity.online();
      untracked(() => this.refreshItems());
    });
    // Offline sales reached the server: say so, flag stock that went negative, re-read stock.
    effect(() => {
      const synced = this.offlineSales.synced();
      untracked(() => this.announceSynced(synced.slice(0, synced.length - this.syncedSeen)));
      this.syncedSeen = synced.length;
    });
    // Widening the window past the drawer breakpoint closes the drawer (else the catalog stays inert).
    // Anything put in the sale after a clear (a scan, a tile) means the cleared sale isn't coming back.
    effect(() => {
      if (!this.cart.isEmpty()) untracked(() => this.dropUndo());
    });
    this.destroyRef.onDestroy(() => clearTimeout(this.undoTimer));
    const drawer = window.matchMedia(DRAWER_QUERY);
    const onChange = () => { if (!drawer.matches) this.saleOpen.set(false); };
    drawer.addEventListener('change', onChange);
    this.destroyRef.onDestroy(() => drawer.removeEventListener('change', onChange));
  }

  get currencySymbol(): string { return this.format.currencySymbol; }

  /** A search or a category narrows the grid (else an empty grid means the store has nothing in stock). */
  get hasFilter(): boolean {
    return !!this.query.trim() || this.activeCategory() !== ALL;
  }

  get remaining(): number {
    return round2(this.cart.total() - this.payments().reduce((sum, p) => sum + p.amount, 0));
  }

  /** Points can be offered as a tender now (spent online only, once per sale, by the sale's customer). */
  get canOfferPoints(): boolean {
    return !!this.cart.redemption() && !!this.cart.customer() && this.connectivity.online()
      && !this.payments().some(p => p.method === 'points');
  }

  /** Most points the current entry can take: what the customer has, and no more than what's left to pay. */
  get maxPoints(): number {
    const rules = this.cart.redemption();
    const balance = this.cart.customer()?.loyaltyPoints ?? 0;
    if (!rules) return 0;
    return Math.max(0, Math.min(balance, Math.floor((this.remaining + FLOAT_TOLERANCE) / rules.pointValue)));
  }

  /** Why the points typed can't be spent (translated), or null. Same rules as the server's. */
  get pointsError(): string | null {
    const rules = this.cart.redemption();
    const points = this.points ?? 0;
    if (!rules || this.method() !== 'points' || !points) return null;
    const balance = this.cart.customer()?.loyaltyPoints ?? 0;
    if (!Number.isInteger(points) || points < 0) return this.transloco.translate('errors.PAYMENT.POINTS_INVALID');
    if (points < rules.minPoints) return this.transloco.translate('errors.LOYALTY.BELOW_MIN_REDEEM', { min: rules.minPoints });
    if (points > balance) return this.transloco.translate('errors.LOYALTY.INSUFFICIENT_POINTS', { balance, points });
    if (points > this.maxPoints) return this.transloco.translate('pos.points.tooMany', { max: this.maxPoints });
    return null;
  }

  /** What the points typed pay for. */
  get pointsAmount(): number {
    const rules = this.cart.redemption();
    return rules && this.points ? round2(this.points * rules.pointValue) : 0;
  }

  /** What the current entry applies to the sale (never more than what's left). */
  get entryAmount(): number {
    if (this.method() === 'points') return this.pointsError ? 0 : this.pointsAmount;
    const offered = this.method() === 'cash' ? this.tendered ?? 0 : this.amount ?? this.remaining;
    return round2(Math.max(0, Math.min(offered, this.remaining)));
  }

  get change(): number {
    return this.method() === 'cash' && this.tendered ? round2(Math.max(0, this.tendered - this.remaining)) : 0;
  }

  /** Points covering only part of what's left: they are added, and a money tender pays the rest. */
  get canAddPayment(): boolean {
    return !this.completing() && this.method() === 'points' && this.entryAmount > 0 && this.entryAmount < this.remaining;
  }

  /** A money entry below what's left: the customer pays this much now and owes the rest. */
  get isPartial(): boolean {
    return this.method() !== 'points' && this.entryAmount > 0 && this.entryAmount < this.remaining;
  }

  /** What the customer would still owe after a partial payment. */
  get owedAfterEntry(): number {
    return this.isPartial ? round2(this.remaining - this.entryAmount) : 0;
  }

  get canComplete(): boolean {
    if (this.completing() || this.cart.isEmpty() || this.cart.pricingError()) return false;
    if (this.isPartial) return !!this.cart.customer();
    return this.remaining <= 0 || this.entryAmount >= this.remaining;
  }

  /** A partial payment needs a registered customer: pick one without leaving the payment. */
  pickCustomerForPartial(): void {
    if (this.completing()) return;
    this.showCustomerPicker.set(true);
  }

  ngOnInit(): void {
    this.loadPromotions();
    this.posApi.settings().subscribe({
      next: settings => {
        this.maxManualDiscountPercent.set(settings.maxManualDiscountPercent);
        this.applyMoneyMethods(settings);
        void this.offlineCatalog.saveMeta({
          maxManualDiscountPercent: settings.maxManualDiscountPercent,
          cardEnabled: settings.cardEnabled, walletEnabled: settings.walletEnabled,
        });
      },
      error: () => this.offlineCatalog.meta().then(meta => {
        if (meta?.maxManualDiscountPercent) this.maxManualDiscountPercent.set(meta.maxManualDiscountPercent);
        this.applyMoneyMethods(meta);
      }),
    });
    this.taxRateApi.getDefault().subscribe({
      next: rate => { this.applyTaxRate(rate); void this.offlineCatalog.saveMeta({ taxRate: rate }); },
      error: () => this.offlineCatalog.meta().then(meta => meta && this.applyTaxRate(meta.taxRate)),
    });
    // Loyalty on or off decides whether the customer bar, picker and receipt show points.
    this.loyaltySettingsApi.get().subscribe({
      next: rules => {
        this.cart.setLoyaltyEnabled(rules.isEnabled);
        this.cart.setRedemption(rules.isEnabled && rules.redemptionEnabled
          ? { pointValue: rules.pointValue, minPoints: rules.minRedeemPoints } : null);
        void this.offlineCatalog.saveMeta({ loyaltyEnabled: rules.isEnabled });
      },
      error: () => this.offlineCatalog.meta().then(meta => this.cart.setLoyaltyEnabled(meta?.loyaltyEnabled ?? false)),
    });
    this.categoriesApi.list().subscribe({
      next: cats => {
        const names = cats.map(c => c.name);
        this.applyCategories(names);
        void this.offlineCatalog.saveMeta({ categories: names });
      },
      error: () => this.offlineCatalog.meta().then(meta => meta && this.applyCategories(meta.categories)),
    });

    this.search$.pipe(
      debounceTime(UI_TIMINGS.posSearchDebounceMs),
      switchMap(() => {
        const storeId = this.cart.storeId();
        if (!storeId) return of(null);
        this.loadingItems.set(true);
        this.itemsError.set(null);
        const search = this.query.trim() || undefined;
        const category = this.activeCategory() === ALL ? undefined : this.activeCategory();
        const offline = () => from(this.offlineCatalog.search(storeId, search, category)).pipe(map(items => ({ items })));
        if (!this.connectivity.online()) return offline();
        return this.posApi.items(storeId, { search, category }).pipe(
          catchError(e => {
            if (isNetworkError(e)) return offline();
            this.itemsError.set(this.errors.message(e));
            return of(null);
          }));
      }),
      takeUntilDestroyed(this.destroyRef),
    ).subscribe(page => {
      this.loadingItems.set(false);
      if (page) this.items.set(page.items);
    });

    this.storesApi.list().subscribe({
      next: stores => {
        this.applyStores(stores);
        void this.offlineCatalog.saveMeta({ stores });
        const storeId = this.cart.storeId();
        if (storeId) this.offlineCatalog.keepFresh(storeId);
      },
      error: e => {
        if (!isNetworkError(e)) { this.itemsError.set(this.errors.message(e)); return; }
        this.offlineCatalog.meta().then(meta => this.applyStores(meta?.stores ?? []));
      },
    });
    void this.offlineSales.load();
  }

  /** The scan bar is focused whenever the POS opens (autofocus only fires on full page loads). */
  ngAfterViewInit(): void {
    this.focusScan();
  }

  selectStore(storeId: string): void {
    this.dropUndo(); // a cleared sale belongs to the store it was rung up at
    this.cart.selectStore(storeId);
    if (this.connectivity.online()) this.offlineCatalog.keepFresh(storeId);
    this.refreshItems();
  }

  setCategory(category: string): void {
    this.activeCategory.set(category);
    this.refreshItems();
  }

  onQueryChange(): void {
    this.refreshItems();
  }

  /** Enter in the scan bar: exact barcode / SKU lookup (what a wedge scanner sends); `12*code` adds 12. */
  scan(): void {
    const input = this.scanInput?.nativeElement;
    // The box itself is the truth: with event coalescing, `query` may not be rendered yet.
    const typed = (input?.value ?? this.query).trim();
    const storeId = this.cart.storeId();
    if (!typed || !storeId) return;
    // Clear at once — the element, not only the model. A scanner sends codes back to back; with
    // event coalescing Angular renders once per frame, and a slow till can receive this code's
    // Enter and the next code before that frame. The model goes code → '' between two renders,
    // Angular sees no change and never clears the box, so the next code is appended to this one
    // (this lost scans on CI).
    if (input) input.value = '';
    this.query = '';
    this.refreshItems();
    const multiplied = parseMultipliedScan(typed);
    const code = multiplied?.code ?? typed;
    const quantity = multiplied?.quantity ?? 1;
    if (quantity < 1 || quantity > POS.maxScanMultiplier) {
      this.flash(this.transloco.translate('pos.scanQuantityInvalid', { max: this.format.number(POS.maxScanMultiplier) }));
      this.restoreScan(typed);
      return;
    }
    this.lookup(storeId, code).subscribe({
      next: item => { if (!this.addToCart(item, quantity)) this.restoreScan(typed); },
      error: e => { this.flash(this.errors.message(e)); this.restoreScan(typed); },
    });
  }

  /**
   * Adds `quantity` units (a tile tap or a scan is one; `12*code` is twelve) — as many as the stock
   * allows, saying so when it caps them. False when nothing was added.
   */
  addToCart(item: PosItem, quantity = 1): boolean {
    const added = item.onHand > 0 ? this.cart.addMany(item, quantity) : 0;
    if (added < quantity) {
      this.flash(this.transloco.translate('pos.notEnoughStock', { sku: item.sku, onHand: item.onHand }));
    }
    if (!added) return false;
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

  /**
   * The quantity typed into a cart line (on change, blur or Enter): a whole number, kept between 1
   * and the stock on hand; anything else (empty, decimals, above `POS.maxTypedQuantity`) puts the
   * line's quantity back. Enter returns to the scan bar.
   */
  commitQuantity(line: CartLine, input: HTMLInputElement, backToScan = false): void {
    const typed = input.value.trim() === '' ? Number.NaN : Number(input.value);
    if (Number.isInteger(typed) && typed <= POS.maxTypedQuantity) {
      const before = this.cart.lines().find(l => l.variantId === line.variantId)?.quantity ?? 0;
      const wanted = Math.max(1, typed);
      const now = this.cart.setQuantity(line.variantId, wanted);
      if (now !== null && wanted > now) {
        this.flash(this.transloco.translate('pos.notEnoughStock', { sku: line.sku, onHand: line.onHand }));
      }
      if (now !== null && now > before) this.markAdded(line.variantId);
    }
    // The box shows what the line holds now (the binding doesn't re-render an unchanged quantity).
    const current = this.cart.lines().find(l => l.variantId === line.variantId)?.quantity;
    if (current !== undefined) input.value = String(current);
    if (backToScan) this.focusScan();
  }

  /** Clear sale: empties the cart at once, with a few seconds to undo it (no confirm dialog). */
  voidCart(): void {
    const snapshot = this.cart.snapshot();
    this.cart.clear();
    this.clearedSale.set(snapshot);
    clearTimeout(this.undoTimer);
    this.undoTimer = setTimeout(() => this.clearedSale.set(null), POS.undoClearMs);
    this.focusScan();
  }

  /** Puts the cleared sale back exactly as it was. */
  undoClear(): void {
    const snapshot = this.clearedSale();
    this.dropUndo();
    if (!snapshot || !this.cart.isEmpty()) return;
    this.cart.restore(snapshot);
    this.focusScan();
  }

  pickCustomer(customer: CartCustomer): void {
    this.dropUndo(); // undoing would swap this customer for the cleared sale's
    this.cart.setCustomer(customer);
    this.closeCustomerPicker();
  }

  closeCustomerPicker(): void {
    this.showCustomerPicker.set(false);
    // Opened from the payment (a partial payment needs a customer): carry on paying.
    if (this.showPayment()) this.focusEntry();
    else this.focusScan();
  }

  /** Narrow screens: open the sale drawer, with focus on its close button. */
  openSale(): void {
    this.saleOpen.set(true);
    this.focusLater('.sale-close');
  }

  /** Close the sale drawer and give focus back to the bar that opened it. */
  closeSale(): void {
    if (!this.saleOpen()) return;
    this.saleOpen.set(false);
    this.focusLater('.sale-bar-summary');
  }

  // The payment, discount and offline-queue dialogs use appDialog for focus only; Escape for them is
  // handled here (this listener runs before theirs), so a completing sale is never closed.
  @HostListener('document:keydown', ['$event'])
  onKeydown(event: KeyboardEvent): void {
    if (event.key === 'F4') {
      event.preventDefault();
      // A dialog closed by the click just before (e.g. the customer picker) leaves the dialog stack
      // only when change detection runs, so look once that has happened.
      setTimeout(() => {
        if (!this.showQueue() && !this.discountTarget() && !this.showCustomerPicker() && !DialogDirective.anyOpen()) this.openPayment();
      });
    }
    if (event.key === 'Escape') {
      if (this.showCustomerPicker()) return; // the picker (or its add form) closes itself
      if (this.discountTarget()) { this.closeDiscount(); return; }
      if (this.showQueue()) this.showQueue.set(false);
      else if (this.showPayment() && !this.completing()) this.closePayment();
      else if (this.saleOpen()) this.closeSale();
    }
  }

  openPayment(): void {
    if (this.cart.isEmpty() || this.showPayment() || this.cart.pricingError()) return;
    // A promotion may have started or ended (or been edited) since the till loaded them: the total
    // shown must be the one the server will charge.
    this.cart.reprice();
    if (this.connectivity.online()) this.loadPromotions();
    this.saleOpen.set(false);
    this.payments.set([]);
    this.resetEntry();
    this.paymentError.set(null);
    this.lastOrder.set(null);
    this.showPayment.set(true);
    this.focusEntry();
  }

  /** Offers only the methods the business takes; a choice that was turned off goes back to cash. */
  private applyMoneyMethods(settings?: { cardEnabled?: boolean; walletEnabled?: boolean } | null): void {
    const methods = acceptedMoneyMethods(settings);
    this.moneyMethods.set(methods);
    if (this.method() !== 'points' && !methods.includes(this.method())) this.method.set('cash');
  }

  selectMethod(method: PaymentMethodCode): void {
    this.method.set(method);
    this.paymentError.set(null);
    this.focusEntry();
  }

  /** Arrow keys move between payment methods (a radio group with one tab stop). */
  onMethodKey(event: KeyboardEvent, index: number): void {
    const methods = this.paymentMethods;
    const next = radioKeyStep(event, index, methods.length);
    if (next !== null) {
      this.method.set(methods[next]);
      this.paymentError.set(null);
    }
  }

  /**
   * Enter in the payment entry's amount field (cash tendered, card/wallet amount, points) does what
   * "Complete sale" does, only when that button is enabled — so never while a sale is completing.
   * Points that pay only part of the total keep waiting for "Add payment"; a partial money payment
   * completes only with a customer on the sale.
   */
  completeOnEnter(event: Event): void {
    const key = event as KeyboardEvent;
    if (key.isComposing || key.repeat) return;
    key.preventDefault();
    if (this.canComplete) this.complete();
  }

  /** Adds the current entry as a partial payment; the next tender pays the rest. */
  addPayment(): void {
    if (!this.canAddPayment) return;
    this.payments.update(list => [...list, this.entryPayment(this.entryAmount)]);
    this.resetEntry();
    this.focusEntry();
  }

  removePayment(index: number): void {
    this.payments.update(list => list.filter((_, i) => i !== index));
    this.paymentError.set(null);
  }

  closePayment(): void {
    this.showPayment.set(false);
    this.focusScan();
  }

  complete(): void {
    const storeId = this.cart.storeId();
    if (!this.canComplete || !storeId) return;

    const remaining = this.remaining;
    // A partial payment pays what was typed; anything else pays all that's left.
    const partial = this.isPartial;
    const paying = partial ? this.entryAmount : remaining;
    const request: CheckoutRequest = {
      id: this.cart.orderId(),
      storeId,
      customerId: this.cart.customer()?.id,
      lines: this.cart.lines().map(l => ({ variantId: l.variantId, quantity: l.quantity, discount: l.discount ?? undefined })),
      orderDiscount: this.cart.orderDiscount() ?? undefined,
      payments: paying > 0 ? [...this.payments(), this.entryPayment(paying)] : this.payments(),
      payLater: partial || undefined,
    };

    // Points are spent online only: the balance can't be checked offline.
    const spendsPoints = request.payments.some(p => p.method === 'points');
    if (spendsPoints && !this.connectivity.online()) {
      this.paymentError.set(this.transloco.translate('errors.PAYMENT.POINTS_OFFLINE'));
      return;
    }
    this.completing.set(true);
    this.paymentError.set(null);
    if (!this.connectivity.online()) { void this.completeOffline(request); return; }
    this.posApi.checkout(request).pipe(
      // Another till touched the same stock (409): retry once with the SAME order id, after a short
      // random wait — checkout is idempotent on it, so this can never sell twice.
      catchError(e => e instanceof ApiRequestError && e.status === 409
        ? timer(checkoutRetryDelay()).pipe(switchMap(() => this.posApi.checkout(request)))
        : throwError(() => e)),
    ).subscribe({
      next: order => {
        this.completing.set(false);
        this.lastOrder.set(order);
        this.focusLater('.new-txn-btn');
        this.offlineCatalog.recordSale(storeId, request.lines);
        this.cart.completeSale();
        this.refreshItems();
      },
      error: e => {
        // The connection dropped mid-sale: keep it on the device under the same id. If the server
        // did record it after all, the sync answers "duplicate" and nothing is sold twice.
        if (isNetworkError(e) && !spendsPoints) { void this.completeOffline(request); return; }
        this.completing.set(false);
        this.paymentError.set(this.errors.message(e));
      },
    });
  }

  openLineDiscount(line: CartLine): void {
    if (!this.canDiscount) return;
    this.discountTarget.set({ line });
  }

  openOrderDiscount(): void {
    if (this.cart.isEmpty() || !this.canDiscount) return;
    this.discountTarget.set({ line: null });
  }

  /** What the discount being typed would be taken off: the line's gross, or the sale after line discounts. */
  discountBase(target: { line: CartLine | null }): number {
    if (target.line) {
      const index = this.cart.lines().findIndex(l => l.variantId === target.line!.variantId);
      return this.cart.priced()[index]?.gross ?? 0;
    }
    return round2(this.cart.priced().reduce((sum, l) => sum + l.gross - this.ownDiscount(l.entries), 0));
  }

  /** The line has a promotion that a typed discount would replace. */
  hasPromotion(line: CartLine): boolean {
    const index = this.cart.lines().findIndex(l => l.variantId === line.variantId);
    return this.cart.priced()[index]?.entries.some(e => e.source === 'promotion') ?? false;
  }

  applyDiscount(discount: ManualDiscount | null): void {
    const target = this.discountTarget();
    if (!target) return;
    if (target.line) this.cart.setLineDiscount(target.line.variantId, discount);
    else this.cart.setOrderDiscount(discount);
    this.closeDiscount();
  }

  closeDiscount(): void {
    this.discountTarget.set(null);
    this.focusScan();
  }

  /** A line's own discounts (promotion or typed), without its share of the order discount. */
  ownDiscount(entries: { amount: number }[]): number {
    return round2(entries.reduce((sum, e) => sum + e.amount, 0));
  }

  printReceipt(): void {
    this.receipt?.print();
  }

  newTransaction(): void {
    this.lastOrder.set(null);
    this.showPayment.set(false);
    this.focusScan();
  }

  attributeText(values: Record<string, string>): string {
    return Object.values(values).join(' / ');
  }

  /** The current entry as a payment of `amount`. Cash keeps what was handed over, for the change. */
  private entryPayment(amount: number): CheckoutPaymentRequest {
    const method = this.method();
    if (method === 'points') return { method, amount: this.pointsAmount, points: this.points ?? 0 };
    return method === 'cash'
      ? { method, amount, tenderedAmount: Math.max(amount, this.tendered ?? amount) }
      : { method, amount, reference: this.reference.trim() || undefined };
  }

  private resetEntry(): void {
    this.method.set('cash');
    this.tendered = null;
    this.amount = null;
    this.reference = '';
    this.points = null;
  }

  private dropUndo(): void {
    clearTimeout(this.undoTimer);
    if (this.clearedSale()) this.clearedSale.set(null);
  }

  private markAdded(variantId: string): void {
    this.justAdded.set(variantId);
    clearTimeout(this.justAddedTimer);
    this.justAddedTimer = setTimeout(() => this.justAdded.set(null), UI_TIMINGS.addedHighlightMs);
  }

  private refreshItems(): void {
    this.search$.next();
  }

  /** Rings the sale up on this device; it syncs once the API is reachable. */
  private async completeOffline(request: CheckoutRequest): Promise<void> {
    const user = this.auth.user();
    if (!user) return;
    // Web edition: past the end of the grace days (by this device's clock, the last `/me` said when)
    // no new sale is rung up offline. Sales made before keep their place in the queue and sync.
    const graceEnds = user.subscription?.graceEndsAt;
    if (graceEnds && Date.now() > Date.parse(graceEnds)) {
      this.completing.set(false);
      this.paymentError.set(this.transloco.translate('pos.offline.subscriptionEnded'));
      return;
    }
    const sale: OfflineSale = {
      id: request.id,
      tenantId: user.tenantId,
      storeId: request.storeId,
      store: this.stores().find(s => s.id === request.storeId)?.name ?? '',
      storeAddress: this.stores().find(s => s.id === request.storeId)?.address ?? null,
      cashierUserId: user.id,
      cashier: user.username,
      transactionDateTime: new Date().toISOString(),
      taxRateId: this.taxRateId,
      customerId: request.customerId ?? null,
      customer: this.cart.customer()?.name ?? null,
      // Recorded as charged: the server keeps these line discounts and re-splits the order discount.
      lines: this.cart.lines().map((l, i) => {
        const priced = this.cart.priced()[i];
        return {
          variantId: l.variantId, name: l.name, sku: l.sku, quantity: l.quantity,
          unitPrice: l.unitPrice, taxRatePercent: this.cart.taxRatePercent(),
          discounts: priced.entries.map(e => ({
            source: e.source, promotionId: e.promotionId ?? null, name: e.name ?? null,
            kind: e.kind ?? null, value: e.value ?? null, amount: e.amount, reason: e.reason ?? null,
          })),
          orderShare: round2(priced.discount - this.ownDiscount(priced.entries)),
        };
      }),
      orderDiscount: request.orderDiscount ?? null,
      orderDiscountAmount: this.cart.orderDiscountAmount() ?? 0,
      payments: request.payments,
      payLater: request.payLater ?? false,
      state: 'pending',
    };
    try {
      await this.offlineSales.enqueue(sale);
    } catch {
      this.completing.set(false);
      this.paymentError.set(this.transloco.translate('pos.offline.saveFailed'));
      return;
    }
    this.completing.set(false);
    this.lastOrder.set(offlineOrder(sale));
    this.focusLater('.new-txn-btn');
    this.cart.completeSale();
    this.refreshItems();
  }

  /** Exact lookup on the server, or in the offline catalog when the server can't be reached. */
  private lookup(storeId: string, code: string): Observable<PosItem> {
    const offline = () => from(this.offlineCatalog.scan(storeId, code));
    if (!this.connectivity.online()) return offline();
    return this.posApi.scan(storeId, code).pipe(catchError(e => (isNetworkError(e) ? offline() : throwError(() => e))));
  }

  /** Promotions the till applies; kept on the device for offline sales. */
  private loadPromotions(): void {
    this.promotionsApi.forPos().subscribe({
      next: promotions => { this.applyPromotions(promotions); void this.offlineCatalog.saveMeta({ promotions }); },
      error: () => this.offlineCatalog.meta().then(meta => this.applyPromotions(meta?.promotions ?? [])),
    });
  }

  private applyPromotions(promotions: PosPromotion[]): void {
    this.cart.setPromotions(promotions);
  }

  private applyTaxRate(rate: TaxRate | null): void {
    this.taxRateId = rate?.id ?? null;
    this.cart.setTaxRate(rate?.ratePercent ?? 0);
  }

  private applyCategories(names: string[]): void {
    this.categories.set([ALL, ...names]);
  }

  private applyStores(stores: Store[]): void {
    // A warehouse holds stock but never sells (the API refuses it too).
    stores = stores.filter(s => !s.isWarehouse);
    // A cashier sells at their own branch only (the API refuses any other).
    const bound = this.auth.boundStoreId();
    if (bound) stores = stores.filter(s => s.id === bound);
    this.stores.set(stores);
    const current = this.cart.storeId();
    if (!stores.some(s => s.id === current)) {
      const preferred = stores.find(s => s.id === this.auth.user()?.storeId)
        ?? stores[0];
      if (preferred) this.cart.selectStore(preferred.id);
    }
    this.refreshItems();
  }

  /** Offline sales reached the server: say so (flagging stock that went below zero) and re-read stock. */
  private announceSynced(fresh: { stockShortfalls: string[]; customerWarning?: string | null }[]): void {
    if (!fresh.length) return;
    const shortfalls = [...new Set(fresh.flatMap(s => s.stockShortfalls))];
    const withoutCustomer = fresh.filter(s => s.customerWarning).length;
    const parts = [shortfalls.length
      ? this.transloco.translate('pos.offline.syncedShortfall', { count: fresh.length, skus: shortfalls.join(', ') })
      : this.transloco.translate('pos.offline.synced', { count: fresh.length })];
    if (withoutCustomer) parts.push(this.transloco.translate('pos.offline.customerDropped', { count: withoutCustomer }));
    this.flash(parts.join(' '));
    // The synced sales took stock on the server: bring the copy up to date with only what changed.
    const storeId = this.cart.storeId();
    if (storeId) this.offlineCatalog.refresh(storeId, { force: true });
    this.refreshItems();
  }

  /** A scan that added nothing goes back in the bar for the cashier to see — unless they've moved on. */
  private restoreScan(code: string): void {
    const input = this.scanInput?.nativeElement;
    if (this.query || input?.value) return;     // the cashier already typed something else
    this.query = code;
    if (input) input.value = code;              // same reason as in scan(): don't wait for a render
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

  /** Focus the payment entry's amount field (cash tendered, card/wallet amount, or points). */
  private focusEntry(): void {
    this.focusLater('#cash-tendered, #payment-amount, #points-to-spend');
  }

  /** Focus an element of this screen after the next render (it may not exist yet). */
  private focusLater(selector: string): void {
    setTimeout(() => this.host.nativeElement.querySelector<HTMLElement>(selector)?.focus());
  }
}
