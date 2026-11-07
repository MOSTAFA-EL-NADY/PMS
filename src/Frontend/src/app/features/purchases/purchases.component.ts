import { Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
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
  PURCHASE_ORDER_STATUSES, PURCHASE_STATUS_BADGE, PurchaseOrderStatusCode, PurchaseOrderSummary, PurchaseOrderTotals,
  Supplier, localDate, totalOf,
} from '../../core/models/purchasing.models';
import { LOCALE_PIPES } from '../../shared/pipes/locale-format.pipes';

const NO_TOTALS: PurchaseOrderTotals = { draft: 0, ordered: 0, partiallyReceived: 0, received: 0, closed: 0, cancelled: 0 };

/** Purchase orders: one tile per status (also the status filter), search, supplier and store filters, paged list. */
@Component({
  selector: 'app-purchases',
  standalone: true,
  imports: [FormsModule, RouterLink, TranslocoDirective, ...LOCALE_PIPES],
  templateUrl: './purchases.component.html',
  styleUrl: './purchases.component.scss'
})
export class PurchasesComponent implements OnInit {
  private ordersApi = inject(PurchaseOrdersApi);
  private suppliersApi = inject(SuppliersApi);
  private storesApi = inject(StoresApi);
  private errors = inject(ErrorMessageService);
  private router = inject(Router);
  private destroyRef = inject(DestroyRef);

  readonly statuses = PURCHASE_ORDER_STATUSES;
  readonly badge = PURCHASE_STATUS_BADGE;
  readonly localDate = localDate;
  readonly totalOf = totalOf;

  orders = signal<PurchaseOrderSummary[]>([]);
  totals = signal<PurchaseOrderTotals>(NO_TOTALS);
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

  readonly pageCount = computed(() => Math.max(1, Math.ceil(this.totalCount() / PAGE_SIZES.purchaseOrders)));

  private load$ = new Subject<number>();

  ngOnInit(): void {
    // Every supplier ever used can be filtered on, so inactive ones too.
    this.suppliersApi.all().subscribe({ next: suppliers => this.suppliers.set(suppliers) });
    this.storesApi.list(true).subscribe({ next: stores => this.stores.set(stores) });

    this.load$.pipe(
      debounceTime(UI_TIMINGS.listReloadDebounceMs),
      switchMap(page => {
        this.loading.set(true);
        this.error.set(null);
        const filter = {
          search: this.search.trim() || undefined,
          supplierId: this.supplierId || undefined,
          storeId: this.storeId || undefined,
        };
        return forkJoin({
          list: this.ordersApi.list({ ...filter, status: this.status() ?? undefined, page }),
          totals: this.ordersApi.totals(filter),
        }).pipe(catchError(e => { this.error.set(this.errors.message(e)); return of(null); }));
      }),
      takeUntilDestroyed(this.destroyRef),
    ).subscribe(result => {
      this.loading.set(false);
      if (!result) return;
      this.orders.set(result.list.items);
      this.totalCount.set(result.list.totalCount);
      this.page.set(result.list.page);
      this.totals.set(result.totals);
    });

    this.reload();
  }

  /** Any filter change starts again from page 1. */
  reload(): void { this.load$.next(1); }

  /** A status tile toggles that status as the filter. */
  setStatus(status: PurchaseOrderStatusCode | null): void {
    this.status.set(this.status() === status ? null : status);
    this.reload();
  }

  goToPage(page: number): void {
    if (page < 1 || page > this.pageCount()) return;
    this.load$.next(page);
  }

  open(order: PurchaseOrderSummary): void {
    this.router.navigate(['/purchases', order.id]);
  }
}
