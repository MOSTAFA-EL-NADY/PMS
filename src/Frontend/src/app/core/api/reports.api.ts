import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiService } from './api.service';
import { PagedResult } from '../models/catalog.models';
import {
  CategorySales, InventoryValuationRow, InventoryValuationTotals, ProductPerformance, ProductSort, ReportRange,
  SalesSummary, SalesTrend, SlowMover, StoreSales,
} from '../models/report.models';
import { PAGE_SIZES, REPORTS } from '../config/app-constants';

interface Paging { page?: number; pageSize?: number }

/** Read-only sales and stock reports. Every list is paged. */
@Injectable({ providedIn: 'root' })
export class ReportsApi {
  private api = inject(ApiService);

  /** Totals of the range and of the same length just before it, plus takings per payment method. */
  summary(range: ReportRange): Observable<SalesSummary> {
    return this.api.get<SalesSummary>('report/summary', { ...range });
  }

  /** Net sales per day, days counted in the browser's own time zone. */
  salesTrend(range: ReportRange): Observable<SalesTrend> {
    return this.api.get<SalesTrend>('report/sales-trend', { ...range, timeZone: browserTimeZone() });
  }

  categories(range: ReportRange, paging: Paging = {}): Observable<PagedResult<CategorySales>> {
    return this.api.get<PagedResult<CategorySales>>('report/categories', { ...range, ...this.paging(paging) });
  }

  stores(range: ReportRange, paging: Paging = {}): Observable<PagedResult<StoreSales>> {
    return this.api.get<PagedResult<StoreSales>>('report/stores', { ...range, ...this.paging(paging) });
  }

  products(range: ReportRange, sort: ProductSort, paging: Paging = {}): Observable<PagedResult<ProductPerformance>> {
    return this.api.get<PagedResult<ProductPerformance>>('report/products', { ...range, sort, ...this.paging(paging) });
  }

  inventoryValuation(storeId: string | undefined, paging: Paging = {}): Observable<PagedResult<InventoryValuationRow>> {
    return this.api.get<PagedResult<InventoryValuationRow>>('report/inventory-valuation', { storeId, ...this.paging(paging) });
  }

  inventoryValuationTotals(storeId: string | undefined): Observable<InventoryValuationTotals> {
    return this.api.get<InventoryValuationTotals>('report/inventory-valuation/totals', { storeId });
  }

  slowMovers(storeId: string | undefined, days: number = REPORTS.defaultSlowMoverDays, paging: Paging = {})
    : Observable<PagedResult<SlowMover>> {
    return this.api.get<PagedResult<SlowMover>>('report/slow-movers', { storeId, days, ...this.paging(paging) });
  }

  private paging(paging: Paging) {
    return { page: paging.page ?? 1, pageSize: paging.pageSize ?? PAGE_SIZES.reports };
  }
}

/** The IANA zone the browser runs in ("Africa/Cairo"), so days match the user's calendar. */
export function browserTimeZone(): string {
  return Intl.DateTimeFormat().resolvedOptions().timeZone || 'UTC';
}
