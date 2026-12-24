import { ReportPagerComponent } from '../reports/report-pager.component';
import { SortHeaderComponent } from '../../shared/components/sort-header/sort-header.component';
import { injectListUrl } from '../../core/url/list-url';
import { LoadErrorComponent } from '../../shared/components/load-error/load-error.component';
import { Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { AuthService } from '../../core/auth/auth.service';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { TranslocoDirective } from '@jsverse/transloco';
import { Subject, catchError, debounceTime, forkJoin, of, switchMap } from 'rxjs';
import { StoresApi } from '../../core/api/organization.api';
import { PurchaseOrdersApi, SuppliersApi } from '../../core/api/purchasing.api';
import { PAGE_SIZES, UI_TIMINGS } from '../../core/config/app-constants';
import { ErrorMessageService } from '../../core/i18n/error-message.service';
import { Store } from '../../core/models/inventory.models';
import {
  PAYMENT_STATUS_BADGE, PURCHASE_ORDER_STATUSES, PURCHASE_PAYMENT_STATUSES, PURCHASE_STATUS_BADGE, PurchaseOrderStatusCode,
  PurchaseOrderSummary, PurchaseOrderTotals, PurchasePaymentStatusCode, Supplier, localDate, totalOf,
} from '../../core/models/purchasing.models';
import { LOCALE_PIPES } from '../../shared/pipes/locale-format.pipes';

/** Purchase orders: one tile per status (also the status filter), search, supplier and store filters, paged list. */
@Component({
  selector: 'app-purchases',
  standalone: true,
  imports: [LoadErrorComponent, SortHeaderComponent, ReportPagerComponent, FormsModule, RouterLink, TranslocoDirective, ...LOCALE_PIPES],
  templateUrl: './purchases.component.html',
  styleUrl: './purchases.component.scss'
})
export class PurchasesComponent implements OnInit {
  private ordersApi = inject(PurchaseOrdersApi);
  /** A supplier invoice receives the goods at once, so it also needs purchasing.receive. */
  readonly canRecordInvoice = inject(AuthService).can('purchasing.receive');
  private suppliersApi = inject(SuppliersApi);
  private storesApi = inject(StoresApi);
  private errors = inject(ErrorMessageService);
  private router = inject(Router);
  private url = injectListUrl();
  /** The list's order: a column's code, "-" first for descending, '' = the list's own (UX-02). */
  readonly sort = signal('');
  private destroyRef = inject(DestroyRef);

  readonly statuses = PURCHASE_ORDER_STATUSES;
  readonly paymentStatuses = PURCHASE_PAYMENT_STATUSES;
  readonly badge = PURCHASE_STATUS_BADGE;
  readonly paymentBadge = PAYMENT_STATUS_BADGE;
  readonly localDate = localDate;

  orders = signal<PurchaseOrderSummary[]>([]);
  /** Null until they load, and when they failed to: the tiles then show a dash, never a zero. */
  totals = signal<PurchaseOrderTotals | null>(null);
  suppliers = signal<Supplier[]>([]);
  stores = signal<Store[]>([]);
  totalCount = signal(0);
  page = signal(1);
  loading = signal(false);
  error = signal<string | null>(null);

  search = '';
  supplierId = '';
  storeId = '';
  status = signal<PurchaseOrderStatusCode | null>(null);
  /** A payment status code, `owed` (anything still to pay — the suppliers screen links here with it) or '' for all. */
  payment: PurchasePaymentStatusCode | 'owed' | '' = '';

  readonly pageCount = computed(() => Math.max(1, Math.ceil(this.totalCount() / PAGE_SIZES.purchaseOrders)));

  private load$ = new Subject<number>();

  ngOnInit(): void {
    this.sort.set(this.url.sort(['number', 'supplier', 'created', 'expected', 'total']));
    this.search = this.url.text('search');
    this.supplierId = this.url.text('supplierId');
    this.storeId = this.url.text('store');
    this.status.set(this.url.oneOf('status', this.statuses, null));
    // The suppliers screen links here as ?supplierId=…&owedOnly=true.
    this.payment = this.url.flag('owedOnly') ? 'owed' : this.url.oneOf('payment', ['owed', ...this.paymentStatuses] as const, '');

    // Every supplier ever used can be filtered on, so inactive ones too.
    this.suppliersApi.all().subscribe({ next: suppliers => this.suppliers.set(suppliers) });
    this.storesApi.list(true).subscribe({ next: stores => this.stores.set(stores) });

    this.load$.pipe(
      debounceTime(UI_TIMINGS.listReloadDebounceMs),
      switchMap(page => {
        this.loading.set(true);
        this.error.set(null);
        this.url.write({
          search: this.search.trim(), supplierId: this.supplierId, store: this.storeId, status: this.status(),
          payment: this.payment, owedOnly: null, sort: this.sort(), page,
        });
        const filter = {
          search: this.search.trim() || undefined,
          supplierId: this.supplierId || undefined,
          storeId: this.storeId || undefined,
        };
        return forkJoin({
          list: this.ordersApi.list({
            ...filter, status: this.status() ?? undefined, sort: this.sort() || undefined, page,
            paymentStatus: this.payment && this.payment !== 'owed' ? this.payment : undefined,
            owedOnly: this.payment === 'owed' || undefined,
          }),
          totals: this.ordersApi.totals(filter),
        }).pipe(catchError(e => { this.error.set(this.errors.message(e)); return of(null); }));
      }),
      takeUntilDestroyed(this.destroyRef),
    ).subscribe(result => {
      this.loading.set(false);
      if (!result) { this.totals.set(null); return; }
      // A page past the last one (an address saved before rows left the list): show the last.
      if (!result.list.items.length && result.list.page > 1) { this.load$.next(Math.max(1, Math.ceil(result.list.totalCount / PAGE_SIZES.purchaseOrders))); return; }
      this.orders.set(result.list.items);
      this.totalCount.set(result.list.totalCount);
      this.page.set(result.list.page);
      this.totals.set(result.totals);
    });

    this.load$.next(this.url.page());
  }

  /** Any filter change starts again from page 1. */
  reload(): void { this.load$.next(1); }

  /** A column header was clicked: the server sorts every row, so the list starts again from page 1. */
  setSort(sort: string): void { this.sort.set(sort); this.reload(); }

  /** A status tile toggles that status as the filter. */
  setStatus(status: PurchaseOrderStatusCode | null): void {
    this.status.set(this.status() === status ? null : status);
    this.reload();
  }

  /** The list failed to load: ask again for the same page. */
  retry(): void { this.load$.next(this.page()); }

  goToPage(page: number): void {
    if (page < 1 || page > this.pageCount()) return;
    this.load$.next(page);
  }

  count(status: PurchaseOrderStatusCode): number | null {
    const totals = this.totals();
    return totals && totalOf(totals, status);
  }

  open(order: PurchaseOrderSummary): void {
    this.router.navigate(['/purchases', order.id]);
  }
}
