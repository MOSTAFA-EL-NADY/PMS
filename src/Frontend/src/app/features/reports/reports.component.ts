import { LoadErrorComponent } from '../../shared/components/load-error/load-error.component';
import { Component, DestroyRef, ElementRef, HostListener, OnInit, computed, inject, signal } from '@angular/core';
import { AuthService } from '../../core/auth/auth.service';
import { COST_VIEW_PERMISSION } from '../../core/auth/screen-permissions';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective } from '@jsverse/transloco';
import { Subject, catchError, forkJoin, map, of, switchMap } from 'rxjs';
import { StoresApi } from '../../core/api/organization.api';
import { ReportsApi } from '../../core/api/reports.api';
import { REPORTS } from '../../core/config/app-constants';
import { ErrorMessageService } from '../../core/i18n/error-message.service';
import { Store } from '../../core/models/inventory.models';
import {
  AGING_BUCKETS, CashierReportRow, CashierReportTotals, CategorySales, CostChange, InventoryValuationRow, SupplierAgingRow, SupplierReportRow, SupplierReportTotals, InventoryValuationTotals, PRODUCT_SORTS, ProductPerformance, ProductSort,
  ReportRange, SalesSummary, SalesTrendPoint, SlowMover, StoreSales,
} from '../../core/models/report.models';
import { LOCALE_PIPES } from '../../shared/pipes/locale-format.pipes';
import { PagedTable } from './paged-table';
import {
  REPORT_PERIODS, ReportPeriod, barHeight, dayCount, periodDays, toReportRange,
} from './report-period';
import { TrendChartComponent } from './trend-chart/trend-chart.component';
import { ReportPagerComponent } from './report-pager.component';
import { focusTab, tabKeyTarget } from './tab-keys';
import { ProfitReport } from '../../core/models/expense.models';
import { ExportFormat, ReportExportService } from './export/report-export.service';
import { TimeZoneService } from '../../core/time/time-zone.service';
import { todayIn } from '../../core/time/zoned-date';

/** Tab codes → `reports.tabs.*`. */
export const REPORT_TABS = ['sales', 'products', 'cashiers', 'profit', 'suppliers', 'inventory'] as const;
export type ReportTab = typeof REPORT_TABS[number];

/**
 * The permissions each tab's data needs (any one of them): sales and products are sales figures;
 * profit, suppliers and stock value show costs, which only the owner sees (`reports.profit`); the
 * cashier report is open to anyone who sells — without `sales.view.all` it holds only their own row.
 * Mirrors the API's `[RequiresPermission]`.
 */
export const REPORT_TAB_PERMISSIONS: Readonly<Record<ReportTab, readonly string[]>> = {
  sales: ['reports.sales'], products: ['reports.sales'],
  cashiers: ['pos.sell', 'sales.view.all', 'reports.sales'],
  profit: ['reports.profit'], suppliers: ['reports.profit'], inventory: ['reports.profit'],
};

/** Sales, product and stock reports over a period, for one store or all. */
@Component({
  selector: 'app-reports',
  standalone: true,
  imports: [LoadErrorComponent, TrendChartComponent, FormsModule, TranslocoDirective, ReportPagerComponent, ...LOCALE_PIPES],
  templateUrl: './reports.component.html',
  styleUrl: './reports.component.scss'
})
export class ReportsComponent implements OnInit {
  private reportsApi = inject(ReportsApi);
  private storesApi = inject(StoresApi);
  private errors = inject(ErrorMessageService);
  private destroyRef = inject(DestroyRef);
  private exporter = inject(ReportExportService);
  private host = inject(ElementRef<HTMLElement>);

  private auth = inject(AuthService);
  private zones = inject(TimeZoneService);
  /** Only the tabs this user's role may open. */
  readonly tabs = REPORT_TABS.filter(tab => this.auth.canAny(REPORT_TAB_PERMISSIONS[tab]));
  /** Without `sales.view.all` the cashier report holds only the user's own figures. */
  readonly ownCashierOnly = !this.auth.can('sales.view.all');
  readonly periods = REPORT_PERIODS;
  /** Sorting by profit or margin ranks by cost, so it is offered only with catalog.cost.view (the API refuses it otherwise). */
  readonly sorts = PRODUCT_SORTS.filter(s => this.auth.can(COST_VIEW_PERMISSION) || (s !== 'profit' && s !== 'margin'));
  readonly slowMoverDayChoices = REPORTS.slowMoverDayChoices;
  readonly maxRangeDays = REPORTS.maxRangeDays;

  /** A formatted amount too long for a card at full size (billions with a currency code). */
  isLong(formatted: string | null | undefined): boolean {
    return (formatted?.length ?? 0) > REPORTS.longAmountChars;
  }
  /** Today in the report's zone: the chosen branch's, or the main zone for all branches. */
  get today(): string { return todayIn(this.zone()); }

  /** The first tab the role may open (a cashier has only their own report). */
  tab = signal<ReportTab>(this.tabs[0] ?? 'sales');
  period = signal<ReportPeriod>('thisMonth');
  customFrom = todayIn(this.zones.main());
  customTo = todayIn(this.zones.main());
  storeId = '';
  sort: ProductSort = 'netSales';
  slowMoverDays: number = REPORTS.defaultSlowMoverDays;
  stores = signal<Store[]>([]);

  // ---- suppliers tab ----
  readonly agingBuckets = AGING_BUCKETS;
  supplierTotals = signal<SupplierReportTotals | null>(null);
  readonly supplierRows = new PagedTable<SupplierReportRow>(page => this.reportsApi.suppliers(this.range()!, { page }), this.errors, this.destroyRef);
  readonly supplierAging = new PagedTable<SupplierAgingRow>(
    page => this.reportsApi.supplierAging(this.storeId || undefined, { page }), this.errors, this.destroyRef);
  readonly costChanges = new PagedTable<CostChange>(page => this.reportsApi.costChanges(this.range()!, { page }), this.errors, this.destroyRef);

  // ---- profit tab ----
  profit = signal<ProfitReport | null>(null);
  profitLoading = signal(false);
  profitError = signal<string | null>(null);
  /** Changes on the previous period, worked out by the server. */
  readonly profitChanges = computed(() => this.profit()?.changes ?? null);

  /** Why the chosen range can't be reported on (translation key), or null. */
  rangeProblem = signal<string | null>(null);

  // ---- export ----
  exportOpen = signal(false);
  exporting = signal(false);
  exportError = signal<string | null>(null);

  // ---- sales tab ----
  summary = signal<SalesSummary | null>(null);
  trend = signal<SalesTrendPoint[]>([]);
  /** Net sales over the range, from the server. */
  trendTotal = signal(0);
  salesLoading = signal(false);
  salesError = signal<string | null>(null);
  readonly categories = new PagedTable<CategorySales>(page => this.reportsApi.categories(this.range()!, { page }), this.errors, this.destroyRef);
  readonly storeSales = new PagedTable<StoreSales>(page => this.reportsApi.stores(this.range()!, { page }), this.errors, this.destroyRef);

  // ---- cashiers tab ----
  cashierTotals = signal<CashierReportTotals | null>(null);
  readonly cashierRows = new PagedTable<CashierReportRow>(page => this.reportsApi.cashiers(this.range()!, { page }), this.errors, this.destroyRef);
  /** The cashier whose every figure is open under their row. */
  openCashier = signal<string | null>(null);

  // ---- products tab ----
  readonly products = new PagedTable<ProductPerformance>(
    page => this.reportsApi.products(this.range()!, this.sort, { page }), this.errors, this.destroyRef);

  // ---- inventory tab ----
  valuationTotals = signal<InventoryValuationTotals | null>(null);
  readonly valuation = new PagedTable<InventoryValuationRow>(
    page => this.reportsApi.inventoryValuation(this.storeId || undefined, { page }), this.errors, this.destroyRef);
  readonly slowMovers = new PagedTable<SlowMover>(
    page => this.reportsApi.slowMovers(this.storeId || undefined, this.slowMoverDays, { page }), this.errors, this.destroyRef);

  private sales$ = new Subject<ReportRange>();
  /** Tabs whose data matches the current filters. */
  private fresh = new Set<ReportTab>();

  readonly current = computed(() => this.summary()?.current ?? null);
  /** Changes on the previous period, worked out by the server. */
  readonly changes = computed(() => this.summary()?.changes ?? null);
  readonly trendMax = computed(() => Math.max(0, ...this.trend().map(d => d.netSales)));
  readonly categoryMax = computed(() => Math.max(0, ...this.categories.items().map(c => c.netSales)));
  readonly productsHaveEstimates = computed(() => this.products.items().some(p => p.costEstimated));

  ngOnInit(): void {
    this.storesApi.list(true).subscribe({ next: stores => this.stores.set(stores) });

    this.sales$.pipe(
      switchMap(range => {
        this.salesLoading.set(true);
        this.salesError.set(null);
        return forkJoin({
          summary: this.reportsApi.summary(range),
          trend: this.reportsApi.salesTrend(range),
        }).pipe(catchError(e => { this.salesError.set(this.errors.message(e)); return of(null); }));
      }),
      takeUntilDestroyed(this.destroyRef),
    ).subscribe(result => {
      this.salesLoading.set(false);
      if (!result) return;
      this.summary.set(result.summary);
      this.trend.set(result.trend.days);
      this.trendTotal.set(result.trend.total);
    });

    this.reload();
  }

  /** Id of the one tab panel (its content follows the selected tab). */
  readonly panelId = 'reports-panel';

  tabId(tab: ReportTab): string {
    return `reports-tab-${tab}`;
  }

  /** Arrow keys (mirrored in RTL), Home and End move between tabs. */
  onTabKey(event: KeyboardEvent, index: number): void {
    const target = tabKeyTarget(event, index, this.tabs.length);
    if (target === null) return;
    event.preventDefault();
    if (target === index) return;
    this.setTab(this.tabs[target]);
    focusTab(this.tabId(this.tabs[target]));
  }

  setTab(tab: ReportTab): void {
    this.tab.set(tab);
    if (!this.fresh.has(tab)) this.loadTab(tab);
  }

  setPeriod(period: ReportPeriod): void {
    this.period.set(period);
    this.reload();
  }

  /** Filters changed: the visible tab reloads now, the others when they are opened. */
  reload(): void {
    this.fresh.clear();
    this.loadTab(this.tab());
  }

  sortChanged(): void {
    this.products.load();
  }

  slowMoverDaysChanged(): void {
    this.slowMovers.load();
  }

  /** The API range for the chosen period, or null (with `rangeProblem` set) when it is not usable. */
  /** The export menu closes on Escape and on a click anywhere outside it. */
  @HostListener('document:keydown.escape')
  closeExportMenu(): void {
    this.exportOpen.set(false);
  }

  @HostListener('document:click', ['$event'])
  onDocumentClick(event: MouseEvent): void {
    const menu = (this.host.nativeElement as HTMLElement).querySelector('.export-menu');
    if (this.exportOpen() && menu && !menu.contains(event.target as Node)) this.exportOpen.set(false);
  }

  /** Exports the visible tab — same period, store, sort and days — with every row, in the user's language. */
  async exportAs(format: ExportFormat): Promise<void> {
    this.exportOpen.set(false);
    this.exportError.set(null);
    const tab = this.tab();
    const range = tab === 'inventory' ? null : this.range();
    if (tab !== 'inventory' && !range) return;
    this.exporting.set(true);
    try {
      await this.exporter.export({
        tab, format, range,
        days: tab === 'inventory' ? null : periodDays(this.period(), this.today, { from: this.customFrom, to: this.customTo }),
        storeId: this.storeId || undefined,
        storeName: this.stores().find(s => s.id === this.storeId)?.name ?? null,
        sort: this.sort,
        slowMoverDays: this.slowMoverDays,
      });
    } catch (e) {
      // The screen shows a translated message; the log keeps the real cause for whoever investigates.
      console.error('[reports] Export failed:', e instanceof Error ? (e.stack ?? e.message) : e);
      this.exportError.set(this.errors.message(e));
    } finally {
      this.exporting.set(false);
    }
  }

  range(): ReportRange | null {
    const days = periodDays(this.period(), this.today, { from: this.customFrom, to: this.customTo });
    if (!days) {
      this.rangeProblem.set('reports.invalidRange');
      return null;
    }
    if (dayCount(days) > REPORTS.maxRangeDays) {
      this.rangeProblem.set('reports.rangeTooLong');
      return null;
    }
    this.rangeProblem.set(null);
    return toReportRange(days, this.zone(), this.storeId);
  }

  /** The zone the report's days are counted in — the same one the API uses for this branch or for all branches. */
  private zone(): string {
    return this.zones.forStore(this.storeId);
  }

  private loadTab(tab: ReportTab): void {
    if (tab === 'inventory') {
      // Stock is "now": it ignores the period, only the store matters.
      this.reportsApi.inventoryValuationTotals(this.storeId || undefined).subscribe({
        next: totals => this.valuationTotals.set(totals),
        error: e => this.valuation.error.set(this.errors.message(e)),
      });
      this.valuation.load();
      this.slowMovers.load();
      this.fresh.add(tab);
      return;
    }

    const range = this.range();
    if (!range) {
      this.summary.set(null);
      this.trend.set([]);
      this.trendTotal.set(0);
      this.categories.clear();
      this.storeSales.clear();
      this.products.clear();
      this.cashierTotals.set(null);
      this.cashierRows.clear();
      this.profit.set(null);
      this.supplierTotals.set(null);
      this.supplierRows.clear();
      this.costChanges.clear();
      return;
    }
    if (tab === 'sales') {
      this.sales$.next(range);
      this.categories.load();
      this.storeSales.load();
    } else if (tab === 'cashiers') {
      this.openCashier.set(null);
      this.cashierTotals.set(null);
      this.reportsApi.cashierTotals(range).subscribe({
        next: totals => this.cashierTotals.set(totals),
        error: e => this.cashierRows.error.set(this.errors.message(e)),
      });
      this.cashierRows.load();
    } else if (tab === 'profit') {
      this.loadProfit(range);
    } else if (tab === 'suppliers') {
      this.reportsApi.supplierTotals(range).subscribe({
        next: totals => this.supplierTotals.set(totals),
        error: e => this.supplierRows.error.set(this.errors.message(e)),
      });
      this.supplierRows.load();
      this.supplierAging.load();
      this.costChanges.load();
    } else {
      this.products.load();
    }
    this.fresh.add(tab);
  }

  private loadProfit(range: ReportRange): void {
    this.profitLoading.set(true);
    this.profitError.set(null);
    this.reportsApi.profit(range).subscribe({
      next: p => { this.profit.set(p); this.profitLoading.set(false); },
      error: e => { this.profitError.set(this.errors.message(e)); this.profitLoading.set(false); },
    });
  }

  /** Opens or closes every figure of one cashier. */
  toggleCashier(userId: string): void {
    this.openCashier.set(this.openCashier() === userId ? null : userId);
  }

  categoryWidth(value: number): string {
    return barHeight(value, this.categoryMax());
  }

  trendClass(change: number | null | undefined, higherIsBetter = true): string {
    if (change === null || change === undefined || change === 0) return 'kpi-trend';
    return (change > 0) === higherIsBetter ? 'kpi-trend up' : 'kpi-trend down';
  }
}
