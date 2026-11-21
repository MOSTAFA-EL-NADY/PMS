import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiService } from './api.service';
import { PagedResult } from '../models/catalog.models';
import {
  CategorySales, InventoryValuationRow, InventoryValuationTotals, ProductPerformance, ProductSort, ReportRange,
  SalesSummary, SalesTrend, SlowMover, StoreSales,
} from '../models/report.models';
import { PAGE_SIZES, REPORTS } from '../config/app-constants';
import { ProfitReport } from '../models/expense.models';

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

  /** Profit and loss: gross profit − expenses = net profit, expense days in the browser's time zone. */
  profit(range: ReportRange): Observable<ProfitReport> {
    return this.api.get<ProfitReport>('report/profit', { ...range, timeZone: browserTimeZone() });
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

  // ---- every row, for exports (walks the pages; see ApiService.getAll) ----

  allCategories(range: ReportRange): Observable<CategorySales[]> {
    return this.api.getAll<CategorySales>('report/categories', { ...range });
  }

  allStores(range: ReportRange): Observable<StoreSales[]> {
    return this.api.getAll<StoreSales>('report/stores', { ...range });
  }

  allProducts(range: ReportRange, sort: ProductSort): Observable<ProductPerformance[]> {
    return this.api.getAll<ProductPerformance>('report/products', { ...range, sort });
  }

  allInventoryValuation(storeId: string | undefined): Observable<InventoryValuationRow[]> {
    return this.api.getAll<InventoryValuationRow>('report/inventory-valuation', { storeId });
  }

  allSlowMovers(storeId: string | undefined, days: number): Observable<SlowMover[]> {
    return this.api.getAll<SlowMover>('report/slow-movers', { storeId, days });
  }

  private paging(paging: Paging) {
    return { page: paging.page ?? 1, pageSize: paging.pageSize ?? PAGE_SIZES.reports };
  }
}

/** The IANA zone the browser runs in ("Africa/Cairo"), so days match the user's calendar. */
export function browserTimeZone(): string {
  return Intl.DateTimeFormat().resolvedOptions().timeZone || 'UTC';
}
