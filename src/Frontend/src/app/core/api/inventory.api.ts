import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiService } from './api.service';
import { PagedResult } from '../models/catalog.models';
import { AdjustStockRequest, CreateTransferRequest, InventoryItem, StockableVariant, Store } from '../models/inventory.models';

@Injectable({ providedIn: 'root' })
export class InventoryApi {
  private api = inject(ApiService);

  list(opts: { search?: string; category?: string; status?: string; page?: number; pageSize?: number } = {})
    : Observable<PagedResult<InventoryItem>> {
    return this.api.get<PagedResult<InventoryItem>>('inventory', {
      search: opts.search,
      category: opts.category,
      status: opts.status,
      page: opts.page ?? 1,
      pageSize: opts.pageSize ?? 200,
    });
  }

  adjust(request: AdjustStockRequest): Observable<number> {
    return this.api.post<number>('inventory/adjust', request);
  }

  transfer(request: CreateTransferRequest): Observable<string> {
    return this.api.post<string>('inventory/transfer', request);
  }

  stores(): Observable<Store[]> {
    return this.api.get<Store[]>('store');
  }

  stockableVariants(storeId: string): Observable<StockableVariant[]> {
    return this.api.get<StockableVariant[]>('inventory/stockable', { storeId });
  }
}
