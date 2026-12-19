import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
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

  /** Per supplier over the range; payment days in the browser's time zone. */
  suppliers(range: ReportRange, paging: Paging = {}): Observable<PagedResult<SupplierReportRow>> {
    return this.api.get<PagedResult<SupplierReportRow>>('report/suppliers', { ...range, timeZone: browserTimeZone(), ...this.paging(paging) });
  }

  supplierTotals(range: ReportRange): Observable<SupplierReportTotals> {
    return this.api.get<SupplierReportTotals>('report/suppliers/totals', { ...range, timeZone: browserTimeZone() });
  }

  /** Owed now per supplier, by days since the goods arrived (ignores the period). */
  supplierAging(storeId: string | undefined, paging: Paging = {}): Observable<PagedResult<SupplierAgingRow>> {
    return this.api.get<PagedResult<SupplierAgingRow>>('report/suppliers/aging', { storeId, timeZone: browserTimeZone(), ...this.paging(paging) });
  }

  costChanges(range: ReportRange, paging: Paging = {}): Observable<PagedResult<CostChange>> {
    return this.api.get<PagedResult<CostChange>>('report/cost-changes', { ...range, ...this.paging(paging) });
  }

  // ---- every row, for exports (walks the pages; see ApiService.getAll) ----

  allSuppliers(range: ReportRange): Observable<SupplierReportRow[]> {
    return this.api.getAll<SupplierReportRow>('report/suppliers', { ...range, timeZone: browserTimeZone() });
  }

  allSupplierAging(storeId: string | undefined): Observable<SupplierAgingRow[]> {
    return this.api.getAll<SupplierAgingRow>('report/suppliers/aging', { storeId, timeZone: browserTimeZone() });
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
