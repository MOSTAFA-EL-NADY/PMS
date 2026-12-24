import { Injectable, inject } from '@angular/core';
import { Observable, map } from 'rxjs';
import { ApiService } from './api.service';
import {
  CategoryDto,
  LabelSummary,
  PagedResult,
  ProductDetail,
  ProductListItem,
  ProductMedia,
  SaveProductRequest,
} from '../models/catalog.models';
import { PAGE_SIZES } from '../config/app-constants';

/** The Products list's filters, all applied by the server over the whole catalog. */
export interface ProductListFilters {
  search?: string;
  category?: string;
  status?: string;
  storeId?: string;
  priceCheck?: string;
  /** ISO instant: only items whose selling price changed at or after it. */
  priceChangedSince?: string;
}

function filterParams(f: ProductListFilters): Record<string, string | undefined> {
  return {
    search: f.search, category: f.category, status: f.status, storeId: f.storeId,
    priceCheck: f.priceCheck, priceChangedSince: f.priceChangedSince,
  };
}

@Injectable({ providedIn: 'root' })
export class ProductsApi {
  private api = inject(ApiService);

  /** One page of variants; `storeId` judges stock and its status at that branch only. */
  list(opts: ProductListFilters & { sort?: string; page?: number; pageSize?: number } = {})
    : Observable<PagedResult<ProductListItem>> {
    return this.api.get<PagedResult<ProductListItem>>('product', {
      ...filterParams(opts),
      sort: opts.sort || undefined,
      page: opts.page ?? 1,
      pageSize: opts.pageSize ?? PAGE_SIZES.products,
    });
  }

  /** How many items labels would be printed for: all the filters match, and those in stock at the store. */
  labelSummary(filters: ProductListFilters = {}): Observable<LabelSummary> {
    return this.api.get<LabelSummary>('product/labels/summary', filterParams(filters));
  }

  /**
   * Every variant the filters match (the server filters), in bulk pages one at a time, in the list's
   * order: by product name, its default variant first, then SKU. E.g. for printing their labels.
   * `inStockOnly` leaves out what has no unit on hand at the store.
   */
  listAll(filters: ProductListFilters = {}, inStockOnly = false): Observable<ProductListItem[]> {
    return this.api.getAllByCursor<ProductListItem>('product/bulk', { ...filterParams(filters), inStockOnly: inStockOnly || undefined }).pipe(
      map(items => items.sort((a, b) => a.name.localeCompare(b.name)
        || Number(b.isPrimary) - Number(a.isPrimary) || a.sku.localeCompare(b.sku))));
  }

  /** How many active items sell below their cost, over the whole catalog (needs `catalog.cost.view`). */
  belowCostCount(): Observable<number> {
    return this.api.get<{ count: number }>('product/below-cost-count').pipe(map(r => r.count));
  }

  get(id: string): Observable<ProductDetail> {
    return this.api.get<ProductDetail>(`product/${id}`);
  }

  create(request: SaveProductRequest): Observable<string> {
    return this.api.post<string>('product', request);
  }

  /** Issues the tenant's next free internal EAN-13 barcode (prefix 200); nothing else is saved. */
  generateInternalBarcode(): Observable<string> {
    return this.api.post<{ barcode: string }>('product/barcodes/internal', {}).pipe(map(r => r.barcode));
  }

  update(id: string, request: SaveProductRequest): Observable<boolean> {
    return this.api.put<boolean>(`product/${id}`, request);
  }

  remove(id: string): Observable<boolean> {
    return this.api.delete<boolean>(`product/${id}`);
  }

  media(productId: string): Observable<ProductMedia[]> {
    return this.api.getAll<ProductMedia>(`product/${productId}/media`);
  }

  uploadMedia(productId: string, file: File): Observable<ProductMedia> {
    const form = new FormData();
    form.append('file', file);
    return this.api.post<ProductMedia>(`product/${productId}/media`, form);
  }

  setPrimaryMedia(mediaId: string): Observable<boolean> {
    return this.api.put<boolean>(`product/media/${mediaId}/primary`, {});
  }

  removeMedia(mediaId: string): Observable<boolean> {
    return this.api.delete<boolean>(`product/media/${mediaId}`);
  }
}

@Injectable({ providedIn: 'root' })
export class CategoriesApi {
  private api = inject(ApiService);

  list(): Observable<CategoryDto[]> {
    return this.api.getAll<CategoryDto>('category');
  }

  /**
   * Creates a category (or returns the one with that name), with any attributes given in the same
   * request. Each attribute's key comes from its label on the server.
   */
  create(name: string, attributes: { label: string }[] = []): Observable<string> {
    return this.api.post<string>('category', attributes.length ? { name, attributes } : { name });
  }

  remove(id: string): Observable<boolean> {
    return this.api.delete<boolean>(`category/${id}`);
  }

  addAttribute(categoryId: string, key: string, label: string): Observable<boolean> {
    return this.api.post<boolean>(`category/${categoryId}/attributes`, { key, label });
  }

  removeAttribute(categoryId: string, key: string): Observable<boolean> {
    return this.api.delete<boolean>(`category/${categoryId}/attributes/${encodeURIComponent(key)}`);
  }
}
