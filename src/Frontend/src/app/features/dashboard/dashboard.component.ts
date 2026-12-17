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
import { ReportPeriod, barHeight, lastDays, parseLocalDate, percentChange, periodDays, toReportRange } from '../reports/report-period';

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
  topProducts: ProductPerformance[];
  recentSales: SalesOrderSummary[];
  lowStock: InventoryItem[];
  lowStockCount: number;
}

/** Manager's first look: today's (or the week's / month's) numbers from real sales, returns and stock. */
@Component({
  selector: 'app-dashboard',
  standalone: true,
  imports: [RouterLink, FormsModule, TranslocoDirective, ...LOCALE_PIPES],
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

  readonly trends = computed(() => {
    const c = this.current(), p = this.previous();
    if (!c || !p) return null;
    return {
      netSales: percentChange(c.netSales, p.netSales),
      saleCount: percentChange(c.saleCount, p.saleCount),
      averageSale: percentChange(c.averageSale, p.averageSale),
      refundTotal: percentChange(c.refundTotal, p.refundTotal),
    };
  });

  readonly trendMax = computed(() => Math.max(0, ...(this.data()?.trend ?? []).map(d => d.netSales)));
  /** Sum of the chart's days and its best day — the chart's text alternative for screen readers. */
  readonly trendTotal = computed(() => (this.data()?.trend ?? []).reduce((sum, d) => sum + d.netSales, 0));
  readonly trendBest = computed(() =>
    (this.data()?.trend ?? []).reduce<SalesTrendPoint | null>((best, d) => (!best || d.netSales > best.netSales ? d : best), null));
  /** Days the chart shows while "Today" is selected. */
  readonly trendDays = REPORTS.dashboardTrendDays;
  /** Label every n-th bar so a month of days stays readable. */
  readonly labelStep = computed(() => Math.max(1, Math.ceil((this.data()?.trend.length ?? 0) / REPORTS.maxTrendLabels)));

  /** Payment shares of what was received (refunds are not a share of takings). */
  readonly mix = computed(() => {
    const mix = this.data()?.summary.paymentMix ?? [];
    const total = mix.reduce((sum, m) => sum + Math.max(0, m.received), 0);
    return mix.map(m => ({ ...m, pct: total > 0 ? (Math.max(0, m.received) / total) * 100 : 0, color: MIX_COLORS[m.method] }));
  });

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
        const days = periodDays(this.period())!;
        const range = toReportRange(days, storeId);
        // A single day makes no chart: today shows the last week instead.
        const trendDays = this.period() === 'today' ? lastDays(REPORTS.dashboardTrendDays) : days;
        const card = { page: 1, pageSize: PAGE_SIZES.dashboardCard };
        return forkJoin({
          summary: this.reportsApi.summary(range),
          trend: this.reportsApi.salesTrend(toReportRange(trendDays, storeId)).pipe(map(t => t.days)),
          topProducts: this.reportsApi.products(range, 'netSales', card).pipe(map(p => p.items)),
          recentSales: this.posApi.orders({ storeId, ...card }).pipe(map(p => p.items)),
          // Stock alerts follow the store picker like every other card.
          out: this.inventoryApi.list({ status: 'out', storeId, ...card }),
          low: this.inventoryApi.list({ status: 'low', storeId, ...card }),
        }).pipe(
          map(r => ({
            summary: r.summary,
            trend: r.trend,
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

  barHeight(value: number): string {
    return barHeight(value, this.trendMax());
  }

  day(point: SalesTrendPoint): Date {
    return parseLocalDate(point.date);
  }

  trendClass(change: number | null | undefined, higherIsBetter = true): string {
    if (change === null || change === undefined || change === 0) return 'kpi-trend';
    return (change > 0) === higherIsBetter ? 'kpi-trend up' : 'kpi-trend down';
  }

  mixTrack(_: number, m: PaymentMix): string {
    return m.method;
  }
}
