import { ReportPagerComponent } from '../reports/report-pager.component';
import { SortHeaderComponent } from '../../shared/components/sort-header/sort-header.component';
import { injectListUrl } from '../../core/url/list-url';
import { LoadErrorComponent } from '../../shared/components/load-error/load-error.component';
import { Component, DestroyRef, OnInit, ViewChild, computed, inject, signal } from '@angular/core';
import { AuthService } from '../../core/auth/auth.service';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { Subject, catchError, debounceTime, of, switchMap } from 'rxjs';
import { StoresApi } from '../../core/api/organization.api';
import { PosApi } from '../../core/api/pos.api';
import { LocaleFormatService } from '../../core/i18n/locale-format.service';
import { ErrorMessageService } from '../../core/i18n/error-message.service';
import { Store } from '../../core/models/inventory.models';
import { CollectBalanceRequest, acceptedMoneyMethods, OrderStatusCode, PaymentStatusCode, SalesOrder, SalesOrderSummary } from '../../core/models/pos.models';
import { DialogDirective } from '../../shared/directives/dialog.directive';
import { LOCALE_PIPES } from '../../shared/pipes/locale-format.pipes';
import { TimeZoneService } from '../../core/time/time-zone.service';
import { addDays, startOfDayIn, todayIn } from '../../core/time/zoned-date';
import { ReceiptComponent } from '../pos/receipt/receipt.component';
import { ReturnWizardComponent } from '../returns/return-wizard/return-wizard.component';
import { FIELD_LENGTHS, PAGE_SIZES, SALES_PERIOD_DAYS, UI_TIMINGS } from '../../core/config/app-constants';
import { round2 } from '../pos/state/sale-math';

type CollectMethod = CollectBalanceRequest['method'];

type Period = 'today' | 'week' | 'month' | 'all';

/** Sales history: find a sale, look at it, reprint its receipt, void it or take items back. */
@Component({
  selector: 'app-sales',
  standalone: true,
  imports: [LoadErrorComponent, SortHeaderComponent, ReportPagerComponent, FormsModule, RouterLink, TranslocoDirective, ReceiptComponent, ReturnWizardComponent, DialogDirective, ...LOCALE_PIPES],
  templateUrl: './sales.component.html',
  styleUrl: './sales.component.scss'
})
export class SalesComponent implements OnInit {
  private posApi = inject(PosApi);
  private auth = inject(AuthService);
  /** Voiding and taking returns depend on the role; the API checks too. */
  readonly canVoid = this.auth.can('sales.void');
  readonly canReturn = this.auth.can('returns.create');
  /** Without `sales.view.all` the API lists only the user's own sales (a receipt number still finds any). */
  readonly seesAllSales = this.auth.can('sales.view.all');
  /** Taking the rest of a sale paid in part (`sales.collect`); a cashier at their own branch only, checked by the API. */
  readonly canCollect = this.auth.can('sales.collect');
  private storesApi = inject(StoresApi);
  private errors = inject(ErrorMessageService);
  private transloco = inject(TranslocoService);
  private format = inject(LocaleFormatService);
  private destroyRef = inject(DestroyRef);
  /** Public: each row shows its time in its own branch's zone. */
  readonly zones = inject(TimeZoneService);
  private route = inject(ActivatedRoute);
  private url = injectListUrl();
  /** The list's order: a column's code, "-" first for descending, '' = the list's own (UX-02). */
  readonly sort = signal('');

  @ViewChild(ReceiptComponent) private receipt?: ReceiptComponent;

  readonly periods: Period[] = ['today', 'week', 'month', 'all'];
  readonly statuses: OrderStatusCode[] = ['Completed', 'PartiallyReturned', 'Returned', 'Voided'];
  readonly paymentStatuses: PaymentStatusCode[] = ['PartiallyPaid', 'Paid'];
  /** The money methods the business takes (Settings → Payment methods); all until they've loaded. */
  collectMethods = signal<CollectMethod[]>(acceptedMoneyMethods() as CollectMethod[]);
  readonly fieldLengths = FIELD_LENGTHS;

  stores = signal<Store[]>([]);
  orders = signal<SalesOrderSummary[]>([]);
  totalCount = signal(0);
  page = signal(1);
  loading = signal(false);
  error = signal<string | null>(null);

  search = '';
  storeId = '';
  status: OrderStatusCode | '' = '';
  paymentStatus: PaymentStatusCode | '' = '';
  period = signal<Period>('today');
  /** Only offline sales still waiting for a manager's review. */
  needsReviewOnly = signal(false);

  readonly pageCount = computed(() => Math.max(1, Math.ceil(this.totalCount() / PAGE_SIZES.salesHistory)));

  // ---- detail / void ----
  selected = signal<SalesOrder | null>(null);
  detailLoading = signal(false);
  detailError = signal<string | null>(null);
  voiding = signal(false);
  voidReason = '';
  voidSaving = signal(false);
  voidError = signal<string | null>(null);
  reviewSaving = signal(false);
  reviewError = signal<string | null>(null);
  // ---- collect the rest of a sale paid in part ----
  collecting = signal(false);
  collectMethod = signal<CollectMethod>('cash');
  /** Cash handed over; empty means exactly what is owed. */
  collectTendered: number | null = null;
  collectReference = '';
  collectSaving = signal(false);
  collectError = signal<string | null>(null);
  /** The return wizard, open on the selected sale. */
  returning = signal(false);
  /** The sale the detail dialog is showing (or loading), for "Try again". */
  private detailId: string | null = null;

  private load$ = new Subject<number>();

  ngOnInit(): void {
    this.sort.set(this.url.sort(['number', 'time', 'cashier', 'total']));
    this.search = this.url.text('search');
    this.period.set(this.url.oneOf('period', this.periods, this.period()));
    this.storeId = this.url.text('store');
    this.status = this.url.oneOf('status', this.statuses, '');
    this.paymentStatus = this.url.oneOf('payment', this.paymentStatuses, '');
    this.needsReviewOnly.set(this.seesAllSales && this.url.flag('review'));
    this.storesApi.list(true).subscribe({ next: stores => this.stores.set(stores) });
    // Without the settings every method stays offered and the server decides.
    this.posApi.settings().subscribe({ next: s => this.collectMethods.set(acceptedMoneyMethods(s) as CollectMethod[]), error: () => undefined });

    this.load$.pipe(
      debounceTime(UI_TIMINGS.listReloadDebounceMs),
      switchMap(page => {
        this.loading.set(true);
        this.error.set(null);
        this.url.write({
          search: this.search.trim(), period: this.period() === 'today' ? null : this.period(), store: this.storeId,
          status: this.status, payment: this.paymentStatus, review: this.needsReviewOnly(), sort: this.sort(), page,
        });
        return this.posApi.orders({
          storeId: this.storeId || undefined,
          status: this.status || undefined,
          from: this.periodStart(),
          search: this.search.trim() || undefined,
          needsReview: this.needsReviewOnly() || undefined,
          paymentStatus: this.paymentStatus || undefined,
          sort: this.sort() || undefined,
          page,
        }).pipe(catchError(e => { this.error.set(this.errors.message(e)); return of(null); }));
      }),
      takeUntilDestroyed(this.destroyRef),
    ).subscribe(result => {
      this.loading.set(false);
      if (!result) return;
      // A page past the last one (an address saved before rows left the list): show the last.
      if (!result.items.length && result.page > 1) { this.load$.next(Math.max(1, Math.ceil(result.totalCount / PAGE_SIZES.salesHistory))); return; }
      this.orders.set(result.items);
      this.totalCount.set(result.totalCount);
      this.page.set(result.page);
    });

    this.load$.next(this.url.page());

    // `/sales?order=<id>` (links from the customer page) opens that sale.
    const orderId = this.route.snapshot.queryParamMap.get('order');
    if (orderId) this.openById(orderId);
  }

  toggleNeedsReview(): void {
    this.needsReviewOnly.update(on => !on);
    // A flagged sale may be older than the period shown; look at all of them.
    if (this.needsReviewOnly()) this.period.set('all');
    this.reload();
  }

  /** A manager has looked at a sale flagged for review: it stays as it is, the flag goes. */
  markReviewed(): void {
    const order = this.selected();
    if (!order || this.reviewSaving()) return;
    this.reviewSaving.set(true);
    this.reviewError.set(null);
    this.posApi.markReviewed(order.id).subscribe({
      next: reviewed => {
        this.reviewSaving.set(false);
        this.selected.set(reviewed);
        this.load$.next(this.page());
      },
      error: e => { this.reviewSaving.set(false); this.reviewError.set(this.errors.message(e)); },
    });
  }

  setPeriod(period: Period): void {
    this.period.set(period);
    this.reload();
  }

  /** Any filter change starts again from page 1. */
  reload(): void {
    this.load$.next(1);
  }

  /** A column header was clicked: the server sorts every row, so the list starts again from page 1. */
  setSort(sort: string): void { this.sort.set(sort); this.reload(); }

  goToPage(page: number): void {
    if (page < 1 || page > this.pageCount()) return;
    this.load$.next(page);
  }

  /** The list failed to load: ask again for the same page. */
  retry(): void {
    this.load$.next(this.page());
  }

  open(order: SalesOrderSummary): void {
    this.openById(order.id);
  }

  /** The sale failed to load: ask again. */
  retryDetail(): void {
    if (this.detailId) this.openById(this.detailId);
  }

  private openById(id: string): void {
    this.detailId = id;
    this.selected.set(null);
    this.closeVoid();
    this.reviewError.set(null);
    this.detailError.set(null);
    this.detailLoading.set(true);
    this.posApi.order(id).subscribe({
      next: o => { this.selected.set(o); this.detailLoading.set(false); },
      error: e => { this.detailError.set(this.errors.message(e)); this.detailLoading.set(false); },
    });
  }

  closeDetail(): void {
    this.selected.set(null);
    this.detailError.set(null);
    this.detailLoading.set(false);
    this.closeVoid();
    this.closeCollect();
  }

  /** Escape on the detail dialog: same as its backdrop, one layer at a time. */
  onDetailEscape(): void {
    if (this.returning()) this.closeReturn();
    else if (this.voidSaving() || this.collectSaving()) return;
    else if (this.voiding()) this.closeVoid();
    else if (this.collecting()) this.closeCollect();
    else this.closeDetail();
  }

  get detailOpen(): boolean {
    return this.detailLoading() || !!this.selected() || !!this.detailError();
  }

  print(): void {
    this.receipt?.print();
  }

  /** Change for the cash handed over against what is owed (never negative). */
  collectChange(order: SalesOrder): number {
    return this.collectMethod() === 'cash' && this.collectTendered ? round2(Math.max(0, this.collectTendered - order.balanceDue)) : 0;
  }

  startCollect(): void {
    this.closeVoid();
    this.collectMethod.set('cash');
    this.collectTendered = null;
    this.collectReference = '';
    this.collectError.set(null);
    this.collecting.set(true);
  }

  closeCollect(): void {
    this.collecting.set(false);
    this.collectError.set(null);
  }

  confirmCollect(): void {
    const order = this.selected();
    if (!order || this.collectSaving()) return;
    const method = this.collectMethod();
    if (method === 'cash' && this.collectTendered != null && this.collectTendered < order.balanceDue) {
      this.collectError.set(this.transloco.translate('errors.PAYMENT.TENDER_TOO_LOW',
        { amount: this.format.money(order.balanceDue), tendered: this.format.money(this.collectTendered) }));
      return;
    }
    const request: CollectBalanceRequest = method === 'cash'
      ? { method, tenderedAmount: this.collectTendered ?? undefined }
      : { method, reference: this.collectReference.trim() || undefined };

    this.collectSaving.set(true);
    this.collectError.set(null);
    this.posApi.collectBalance(order.id, request).subscribe({
      next: paid => {
        this.collectSaving.set(false);
        this.collecting.set(false);
        this.selected.set(paid);
        this.load$.next(this.page());
      },
      error: e => { this.collectSaving.set(false); this.collectError.set(this.errors.message(e)); },
    });
  }

  startVoid(): void {
    this.closeCollect();
    this.voidReason = '';
    this.voidError.set(null);
    this.voiding.set(true);
  }

  closeVoid(): void {
    this.voiding.set(false);
    this.voidError.set(null);
  }

  confirmVoid(): void {
    const order = this.selected();
    if (!order || this.voidSaving()) return;
    const reason = this.voidReason.trim();
    if (!reason) { this.voidError.set(this.transloco.translate('sales.void.reasonRequired')); return; }

    this.voidSaving.set(true);
    this.voidError.set(null);
    this.posApi.voidOrder(order.id, reason).subscribe({
      next: voided => {
        this.voidSaving.set(false);
        this.voiding.set(false);
        this.selected.set(voided);
        this.load$.next(this.page());
      },
      error: e => { this.voidSaving.set(false); this.voidError.set(this.errors.message(e)); },
    });
  }

  /** A line's promotion or typed discount (not its share of the sale discount). */
  lineDiscounts(order: SalesOrder, lineId: string) {
    return (order.discounts ?? []).filter(d => d.lineId === lineId);
  }

  orderDiscounts(order: SalesOrder) {
    return (order.discounts ?? []).filter(d => d.source === 'order');
  }

  statusBadge(status: OrderStatusCode): string {
    switch (status) {
      case 'Voided': return 'badge-error';
      case 'Returned':
      case 'PartiallyReturned': return 'badge-warning';
      default: return 'badge-success';
    }
  }

  startReturn(): void {
    this.closeVoid();
    this.closeCollect();
    this.returning.set(true);
  }

  closeReturn(): void {
    this.returning.set(false);
  }

  /** Items came back: show the sale's new status and returned quantities. */
  onReturned(): void {
    const order = this.selected();
    this.load$.next(this.page());
    if (order) this.posApi.order(order.id).subscribe({ next: o => this.selected.set(o) });
  }

  /**
   * Start of the selected period: midnight in the chosen branch's zone (the main zone for all
   * branches), sent as a UTC instant.
   */
  private periodStart(): string | undefined {
    const period = this.period();
    if (period === 'all') return undefined;
    const zone = this.zones.forStore(this.storeId);
    return startOfDayIn(addDays(todayIn(zone), -(SALES_PERIOD_DAYS[period] - 1)), zone).toISOString();
  }
}
