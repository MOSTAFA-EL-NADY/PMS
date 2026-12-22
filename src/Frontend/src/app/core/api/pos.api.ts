import { Injectable, inject } from '@angular/core';
import { Observable, map } from 'rxjs';
import { ApiService } from './api.service';
import { PagedResult } from '../models/catalog.models';
import { CheckoutRequest, CollectBalanceRequest, OfflineSaleRequest, OfflineSaleResult, PosItem, PosItemsSnapshotPage, PosSettings, SalesOrder, SalesOrderFilter, SalesOrderSummary, TaxRate } from '../models/pos.models';
import { PAGE_SIZES } from '../config/app-constants';

@Injectable({ providedIn: 'root' })
export class PosApi {
  private api = inject(ApiService);

  /** Exact barcode / SKU lookup. Fails with `POS.ITEM_NOT_FOUND` when nothing matches. */
  scan(storeId: string, code: string): Observable<PosItem> {
    return this.api.get<PosItem>('pos/items/scan', { storeId, code });
  }

  items(storeId: string, opts: { search?: string; category?: string; page?: number; pageSize?: number } = {})
    : Observable<PagedResult<PosItem>> {
    return this.api.get<PagedResult<PosItem>>('pos/items', {
      storeId,
      search: opts.search,
      category: opts.category,
      page: opts.page ?? 1,
      pageSize: opts.pageSize ?? PAGE_SIZES.posGrid,
    });
  }

  /**
   * The till's offline copy, one bulk page after another (one request at a time). Without
   * `changedSince`: every sellable item at the store, sold-out ones too (offline, a scan of a sold-out
   * code must still find it and say it is out of stock; the grid hides it itself). With it (the
   * `asOf` of the last copy): only what changed since then, and the ids that no longer sell.
   */
  snapshotPages(storeId: string, changedSince?: string): Observable<PosItemsSnapshotPage> {
    return this.api.cursorPages<PosItemsSnapshotPage>('pos/items/snapshot', { storeId, changedSince });
  }

  checkout(request: CheckoutRequest): Observable<SalesOrder> {
    return this.api.post<SalesOrder>('pos/checkout', request);
  }

  /** Records sales rung up offline, as charged (at most `OFFLINE_POS.syncBatchSize` per call). */
  sync(sales: OfflineSaleRequest[]): Observable<OfflineSaleResult[]> {
    return this.api.post<{ results: OfflineSaleResult[] }>('pos/sync', { sales }).pipe(map(r => r.results));
  }

  order(id: string): Observable<SalesOrder> {
    return this.api.get<SalesOrder>(`pos/orders/${id}`);
  }

  /** Sales history, newest first. */
  orders(filter: SalesOrderFilter = {}): Observable<PagedResult<SalesOrderSummary>> {
    return this.api.get<PagedResult<SalesOrderSummary>>('pos/orders', {
      ...filter,
      page: filter.page ?? 1,
      pageSize: filter.pageSize ?? PAGE_SIZES.salesHistory,
    });
  }

  /** Voids a completed sale: stock goes back, the order stays as Voided. */
  voidOrder(id: string, reason: string): Observable<SalesOrder> {
    return this.api.post<SalesOrder>(`pos/orders/${id}/void`, { reason });
  }

  /** Takes the rest of a sale paid in part: it is then paid in full. */
  collectBalance(id: string, request: CollectBalanceRequest): Observable<SalesOrder> {
    return this.api.post<SalesOrder>(`pos/orders/${id}/collect`, request);
  }

  /** A manager has looked at an offline sale flagged for review. */
  markReviewed(id: string): Observable<SalesOrder> {
    return this.api.post<SalesOrder>(`pos/orders/${id}/reviewed`, {});
  }

  /** The tenant's till rules (the manual discount limit). */
  settings(): Observable<PosSettings> {
    return this.api.get<PosSettings>('pos/settings');
  }

  /** Settings → Discounts: saves the manual discount limit only (card and wallet: `savePaymentMethods`). */
  saveSettings(settings: { maxManualDiscountPercent: number }): Observable<PosSettings> {
    return this.api.put<PosSettings>('pos/settings', settings);
  }

  /** Settings → Payment methods: card and wallet on or off (cash is always on). */
  savePaymentMethods(methods: { cardEnabled: boolean; walletEnabled: boolean }): Observable<PosSettings> {
    return this.api.put<PosSettings>('pos/settings/payment-methods', methods);
  }
}

@Injectable({ providedIn: 'root' })
export class TaxRateApi {
  private api = inject(ApiService);

  /** The tenant's default rate, or null when none is set (sales are untaxed). */
  getDefault(): Observable<TaxRate | null> {
    return this.api.get<TaxRate | null>('tax-rate/default');
  }

  setDefault(request: { name: string; ratePercent: number }): Observable<TaxRate> {
    return this.api.put<TaxRate>('tax-rate/default', request);
  }
}
