import { Injectable, inject } from '@angular/core';
import { Observable, map } from 'rxjs';
import { ApiService } from './api.service';
import { PagedResult } from '../models/catalog.models';
import {
  AdjustStockRequest, CreateTransferRequest, InventoryItem, InventoryOverview, SetReorderPointRequest,
  StockableVariant, StockTransfer,
} from '../models/inventory.models';
import { PAGE_SIZES } from '../config/app-constants';

@Injectable({ providedIn: 'root' })
export class InventoryApi {
  private api = inject(ApiService);

  /** `storeId` left out = every store; set, an unknown store answers 404 `STORE.NOT_FOUND`. */
  list(opts: { search?: string; category?: string; status?: string; storeId?: string; sort?: string; page?: number; pageSize?: number } = {})
    : Observable<PagedResult<InventoryItem>> {
    return this.api.get<PagedResult<InventoryItem>>('inventory', {
      search: opts.search,
      category: opts.category,
      status: opts.status,
      storeId: opts.storeId,
      sort: opts.sort || undefined,
      page: opts.page ?? 1,
      pageSize: opts.pageSize ?? PAGE_SIZES.inventory,
    });
  }

  /** Totals over every stock row, in one store or all (unknown store → 404 `STORE.NOT_FOUND`). */
  overview(storeId?: string): Observable<InventoryOverview> {
    return this.api.get<InventoryOverview>('inventory/overview', { storeId });
  }

  adjust(request: AdjustStockRequest): Observable<number> {
    return this.api.post<number>('inventory/adjust', request);
  }

  transfer(request: CreateTransferRequest): Observable<string> {
    return this.api.post<string>('inventory/transfer', request);
  }

  transferHistory(opts: { storeId?: string; page?: number; pageSize?: number } = {})
    : Observable<PagedResult<StockTransfer>> {
    return this.api.get<PagedResult<StockTransfer>>('inventory/transfers', {
      storeId: opts.storeId,
      page: opts.page ?? 1,
      pageSize: opts.pageSize ?? PAGE_SIZES.transferHistory,
    });
  }

  setReorderPoint(request: SetReorderPointRequest): Observable<number> {
    return this.api.put<number>('inventory/reorder-point', request);
  }

  /** Items not yet stocked at the store matching `search` (name, SKU or barcode; searched on the server): one page. */
  stockableVariants(storeId: string, search?: string): Observable<StockableVariant[]> {
    return this.api.get<PagedResult<StockableVariant>>('inventory/stockable', {
      storeId, search: search?.trim() || undefined, page: 1, pageSize: PAGE_SIZES.inventoryPicker,
    }).pipe(map(r => r.items));
  }
}
