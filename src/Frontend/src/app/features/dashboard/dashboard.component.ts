import { Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { TranslocoDirective } from '@jsverse/transloco';
import { Subject, catchError, forkJoin, map, of, switchMap } from 'rxjs';
import { InventoryApi } from '../../core/api/inventory.api';
import { StoresApi } from '../../core/api/organization.api';
import { PosApi } from '../../core/api/pos.api';
import { ReportsApi } from '../../core/api/reports.api';
import { PAGE_SIZES, REPORTS } from '../../core/config/app-constants';
import { ErrorMessageService } from '../../core/i18n/error-message.service';
import { InventoryItem, Store } from '../../core/models/inventory.models';
import { SalesOrderSummary } from '../../core/models/pos.models';
import { PaymentMix, ProductPerformance, SalesSummary, SalesTrendPoint } from '../../core/models/report.models';
import { LOCALE_PIPES } from '../../shared/pipes/locale-format.pipes';
import { ReportPeriod, lastDays, periodDays, toReportRange } from '../reports/report-period';
import { TrendChartComponent } from '../reports/trend-chart/trend-chart.component';
import { TimeZoneService } from '../../core/time/time-zone.service';
import { todayIn } from '../../core/time/zoned-date';

/** Colours of the payment-mix donut, in `PaymentMix` order (cash, card, wallet, points). */
const MIX_COLORS: Record<string, string> = {
  cash: 'var(--color-success)',
  card: 'var(--accent-blue)',
  wallet: 'var(--accent-orange)',
  points: 'var(--color-primary)',
};

interface DashboardData {
  summary: SalesSummary;
  trend: SalesTrendPoint[];
  /** Net sales over the chart's days, from the server. */
  trendTotal: number;
  topProducts: ProductPerformance[];
  recentSales: SalesOrderSummary[];
  lowStock: InventoryItem[];
  lowStockCount: number;
}

/** Manager's first look: today's (or the week's / month's) numbers from real sales, returns and stock. */
@Component({
  selector: 'app-dashboard',
  standalone: true,
  imports: [TrendChartComponent, RouterLink, FormsModule, TranslocoDirective, ...LOCALE_PIPES],
  templateUrl: './dashboard.component.html',
  styleUrl: './dashboard.component.scss'
})
export class DashboardComponent implements OnInit {
  private reportsApi = inject(ReportsApi);
  private posApi = inject(PosApi);
  private inventoryApi = inject(InventoryApi);
  private storesApi = inject(StoresApi);
  private errors = inject(ErrorMessageService);
  private destroyRef = inject(DestroyRef);
  /** Public: the recent-sales card shows each sale in its branch's time. */
  readonly zones = inject(TimeZoneService);

  /** Period codes → `reports.periods.*`. */
  readonly periods: ReportPeriod[] = ['today', 'week', 'month'];
  period = signal<ReportPeriod>('today');
  storeId = '';
  stores = signal<Store[]>([]);

  data = signal<DashboardData | null>(null);
  loading = signal(false);
  error = signal<string | null>(null);

  private load$ = new Subject<void>();

  readonly current = computed(() => this.data()?.summary.current ?? null);
  readonly previous = computed(() => this.data()?.summary.previous ?? null);

  /** Changes on the previous period, worked out by the server. */
  readonly trends = computed(() => this.data()?.summary.changes ?? null);

  readonly trendMax = computed(() => Math.max(0, ...(this.data()?.trend ?? []).map(d => d.netSales)));
  /** Days the chart shows while "Today" is selected. */
  readonly trendDays = REPORTS.dashboardTrendDays;

  /** Payment shares of what was received (refunds are not a share of takings), from the server. */
  readonly mix = computed(() =>
    (this.data()?.summary.paymentMix ?? []).map(m => ({ ...m, pct: m.sharePercent, color: MIX_COLORS[m.method] })));

  readonly donutGradient = computed(() => {
    const parts = this.mix();
    if (!parts.some(p => p.pct > 0)) return 'conic-gradient(var(--border-default) 0deg 360deg)';
    let start = 0;
    const stops = parts.map(p => {
      const end = start + (p.pct / 100) * 360;
      const stop = `${p.color} ${start}deg ${end}deg`;
      start = end;
      return stop;
    });
    return `conic-gradient(${stops.join(', ')})`;
  });

  ngOnInit(): void {
    this.storesApi.list(true).subscribe({ next: stores => this.stores.set(stores) });

    this.load$.pipe(
      switchMap(() => {
        this.loading.set(true);
        this.error.set(null);
        const storeId = this.storeId || undefined;
        // Days are counted in the branch's zone, or the main zone for all branches — as the API counts them.
        const zone = this.zones.forStore(storeId);
        const today = todayIn(zone);
        const days = periodDays(this.period(), today)!;
        const range = toReportRange(days, zone, storeId);
        // A single day makes no chart: today shows the last week instead.
        const trendDays = this.period() === 'today' ? lastDays(REPORTS.dashboardTrendDays, today) : days;
        const card = { page: 1, pageSize: PAGE_SIZES.dashboardCard };
        return forkJoin({
          summary: this.reportsApi.summary(range),
          trend: this.reportsApi.salesTrend(toReportRange(trendDays, zone, storeId)),
          topProducts: this.reportsApi.products(range, 'netSales', card).pipe(map(p => p.items)),
          recentSales: this.posApi.orders({ storeId, ...card }).pipe(map(p => p.items)),
          // Stock alerts follow the store picker like every other card.
          out: this.inventoryApi.list({ status: 'out', storeId, ...card }),
          low: this.inventoryApi.list({ status: 'low', storeId, ...card }),
        }).pipe(
          map(r => ({
            summary: r.summary,
            trend: r.trend.days,
            trendTotal: r.trend.total,
            topProducts: r.topProducts,
            recentSales: r.recentSales,
            lowStock: [...r.out.items, ...r.low.items].slice(0, PAGE_SIZES.dashboardCard),
            lowStockCount: r.out.totalCount + r.low.totalCount,
          })),
          catchError(e => { this.error.set(this.errors.message(e)); return of(null); }),
        );
      }),
      takeUntilDestroyed(this.destroyRef),
    ).subscribe(data => {
      this.loading.set(false);
      if (data) this.data.set(data);
    });

    this.reload();
  }

  setPeriod(period: ReportPeriod): void {
    this.period.set(period);
    this.reload();
  }

  reload(): void {
    this.load$.next();
  }

  trendClass(change: number | null | undefined, higherIsBetter = true): string {
    if (change === null || change === undefined || change === 0) return 'kpi-trend';
    return (change > 0) === higherIsBetter ? 'kpi-trend up' : 'kpi-trend down';
  }

  mixTrack(_: number, m: PaymentMix): string {
    return m.method;
  }
}
