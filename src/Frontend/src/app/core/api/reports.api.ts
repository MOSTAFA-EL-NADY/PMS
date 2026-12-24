import { Injectable, inject } from '@angular/core';
import { Observable, map } from 'rxjs';
import { ApiService } from './api.service';
import { PagedResult } from '../models/catalog.models';
import {
  CashierReportRow, CashierReportTotals, CategorySales, InventoryValuationRow, InventoryValuationTotals, ProductPerformance, ProductSort, ReportRange,
  SalesSummary, SalesTrend, SlowMover, StoreSales, SupplierReportRow, SupplierReportTotals, SupplierAgingRow, CostChange,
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

  /** Net sales per day, days counted in the branch's time zone (the main one for all branches), on the server. */
  salesTrend(range: ReportRange): Observable<SalesTrend> {
    return this.api.get<SalesTrend>('report/sales-trend', { ...range });
  }

  /** Profit and loss: gross profit − expenses = net profit, expense days in the business's time zone, on the server. */
  profit(range: ReportRange): Observable<ProfitReport> {
    return this.api.get<ProfitReport>('report/profit', { ...range });
  }

  categories(range: ReportRange, paging: Paging = {}): Observable<PagedResult<CategorySales>> {
    return this.api.get<PagedResult<CategorySales>>('report/categories', { ...range, ...this.paging(paging) });
  }

  stores(range: ReportRange, paging: Paging = {}): Observable<PagedResult<StoreSales>> {
    return this.api.get<PagedResult<StoreSales>>('report/stores', { ...range, ...this.paging(paging) });
  }

  /** Per cashier, highest net sales first. A user without `sales.view.all` gets only their own row. */
  cashiers(range: ReportRange, paging: Paging = {}): Observable<PagedResult<CashierReportRow>> {
    return this.api.get<PagedResult<CashierReportRow>>('report/cashiers', { ...range, ...this.paging(paging) });
  }

  /** The cashier report's figures over every cashier of the range (all pages), from the server. */
  cashierTotals(range: ReportRange): Observable<CashierReportTotals> {
    return this.api.get<CashierReportTotals>('report/cashiers/totals', { ...range });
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

  // ---- suppliers ----

  /** Per supplier over the range; payment days in the business's time zone, on the server. */
  suppliers(range: ReportRange, paging: Paging = {}): Observable<PagedResult<SupplierReportRow>> {
    return this.api.get<PagedResult<SupplierReportRow>>('report/suppliers', { ...range, ...this.paging(paging) });
  }

  supplierTotals(range: ReportRange): Observable<SupplierReportTotals> {
    return this.api.get<SupplierReportTotals>('report/suppliers/totals', { ...range });
  }

  /** Owed now per supplier, by days since the goods arrived (ignores the period). */
  supplierAging(storeId: string | undefined, paging: Paging = {}): Observable<PagedResult<SupplierAgingRow>> {
    return this.api.get<PagedResult<SupplierAgingRow>>('report/suppliers/aging', { storeId, ...this.paging(paging) });
  }

  costChanges(range: ReportRange, paging: Paging = {}): Observable<PagedResult<CostChange>> {
    return this.api.get<PagedResult<CostChange>>('report/cost-changes', { ...range, ...this.paging(paging) });
  }

  // ---- every row, for exports (walks the pages; see ApiService.getAll) ----

  allSuppliers(range: ReportRange): Observable<SupplierReportRow[]> {
    return this.api.getAll<SupplierReportRow>('report/suppliers', { ...range });
  }

  allSupplierAging(storeId: string | undefined): Observable<SupplierAgingRow[]> {
    return this.api.getAll<SupplierAgingRow>('report/suppliers/aging', { storeId });
  }

  allCostChanges(range: ReportRange): Observable<CostChange[]> {
    return this.api.getAll<CostChange>('report/cost-changes', { ...range });
  }

  allCategories(range: ReportRange): Observable<CategorySales[]> {
    return this.api.getAll<CategorySales>('report/categories', { ...range });
  }

  allStores(range: ReportRange): Observable<StoreSales[]> {
    return this.api.getAll<StoreSales>('report/stores', { ...range });
  }

  allCashiers(range: ReportRange): Observable<CashierReportRow[]> {
    return this.api.getAll<CashierReportRow>('report/cashiers', { ...range });
  }

  allProducts(range: ReportRange, sort: ProductSort): Observable<ProductPerformance[]> {
    return this.api.getAll<ProductPerformance>('report/products', { ...range, sort });
  }

  // The stock lists can hold every item of the catalog: read whole in one request, in the screen's
  // order (the server adds all the stock up for every page). Past the limit it goes on with the cursor; a
  // row that moved between two pages while stock changed is kept once.

  allInventoryValuation(storeId: string | undefined): Observable<InventoryValuationRow[]> {
    return this.api.getAllByCursor<InventoryValuationRow>('report/inventory-valuation/bulk', { storeId }, PAGE_SIZES.stockExport).pipe(map(uniqueByVariant));
  }

  allSlowMovers(storeId: string | undefined, days: number): Observable<SlowMover[]> {
    return this.api.getAllByCursor<SlowMover>('report/slow-movers/bulk', { storeId, days }, PAGE_SIZES.stockExport).pipe(map(uniqueByVariant));
  }

  private paging(paging: Paging) {
    return { page: paging.page ?? 1, pageSize: paging.pageSize ?? PAGE_SIZES.reports };
  }
}

/** The first row of each item, in order. */
function uniqueByVariant<T extends { variantId: string }>(rows: T[]): T[] {
  const seen = new Set<string>();
  return rows.filter(r => !seen.has(r.variantId) && !!seen.add(r.variantId));
}
