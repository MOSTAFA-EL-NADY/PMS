import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiService } from './api.service';
import { PagedResult } from '../models/catalog.models';
import { CheckoutRequest, PosItem, SalesOrder, TaxRate } from '../models/pos.models';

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
      pageSize: opts.pageSize ?? 60,
    });
  }

  checkout(request: CheckoutRequest): Observable<SalesOrder> {
    return this.api.post<SalesOrder>('pos/checkout', request);
  }

  order(id: string): Observable<SalesOrder> {
    return this.api.get<SalesOrder>(`pos/orders/${id}`);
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
