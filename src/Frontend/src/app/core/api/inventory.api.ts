import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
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
  list(opts: { search?: string; category?: string; status?: string; storeId?: string; page?: number; pageSize?: number } = {})
    : Observable<PagedResult<InventoryItem>> {
    return this.api.get<PagedResult<InventoryItem>>('inventory', {
      search: opts.search,
      category: opts.category,
      status: opts.status,
      storeId: opts.storeId,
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

  stockableVariants(storeId: string): Observable<StockableVariant[]> {
    return this.api.getAll<StockableVariant>('inventory/stockable', { storeId });
  }
}
