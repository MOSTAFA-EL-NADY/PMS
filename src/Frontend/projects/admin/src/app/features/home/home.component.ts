import { Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { Subject, catchError, of, switchMap, tap } from 'rxjs';
import { ErrorMessageService } from '@pms/core/i18n/error-message.service';
import { AdminAuthService } from '../../core/admin-auth.service';
import { AdminLanguageService } from '../../core/admin-language.service';
import { STATS_DAY_CHOICES, TOP_TENANTS_PAGE_SIZE } from '../../core/admin-constants';
import { StatsApiService } from '../../core/stats-api.service';
import { OverviewStats, SignupTrend, TopTenant } from '../../core/stats.models';
import { PagedResult, SubscriptionState } from '../../core/tenant.models';
import { AdminBarChartComponent, ChartBar } from '../../shared/admin-bar-chart.component';
import { ADMIN_LOCALES } from '../../shared/admin-date.pipe';
import { AdminDayPipe } from '../../shared/admin-day.pipe';
import { AdminMoneyPipe } from '../../shared/admin-money.pipe';
import { AdminNumberPipe } from '../../shared/admin-number.pipe';
import { AdminPagerComponent } from '../../shared/admin-pager.component';
import { AdminPercentPipe } from '../../shared/admin-percent.pipe';

type Days = (typeof STATS_DAY_CHOICES)[number];
const SHOP_STATES: readonly SubscriptionState[] = ['trial', 'active', 'grace', 'expired', 'suspended'];

/**
 * The panel's first screen: where every shop stands, what came in, and what needs a look. Every figure
 * comes from the server over all the shops. The period of the chart and the busiest shops is in the address.
 */
@Component({
  selector: 'admin-home',
  imports: [TranslocoDirective, RouterLink, AdminBarChartComponent, AdminDayPipe, AdminMoneyPipe, AdminNumberPipe, AdminPagerComponent, AdminPercentPipe],
  templateUrl: './home.component.html',
  styleUrl: './home.component.scss',
})
export class HomeComponent {
  private stats = inject(StatsApiService);
  private errors = inject(ErrorMessageService);
  private transloco = inject(TranslocoService);
  private language = inject(AdminLanguageService);
  private route = inject(ActivatedRoute);
  private router = inject(Router);
  private destroyRef = inject(DestroyRef);

  readonly admin = inject(AdminAuthService).admin;
  readonly dayChoices = STATS_DAY_CHOICES;
  readonly topPageSize = TOP_TENANTS_PAGE_SIZE;
  readonly states = SHOP_STATES;

  readonly days = signal<Days>(this.daysFromUrl());
  readonly topPage = signal(Math.max(1, Number(this.route.snapshot.queryParamMap.get('page')) || 1));

  readonly overview = signal<OverviewStats | null>(null);
  readonly overviewError = signal<string | null>(null);
  readonly trend = signal<SignupTrend | null>(null);
  readonly trendError = signal<string | null>(null);
  readonly top = signal<PagedResult<TopTenant> | null>(null);
  readonly topError = signal<string | null>(null);

  private readonly overviewLoad = new Subject<void>();
  private readonly trendLoad = new Subject<void>();
  private readonly topLoad = new Subject<void>();

  readonly bars = computed<ChartBar[]>(() => {
    const trend = this.trend();
    if (!trend) return [];
    const day = new Intl.DateTimeFormat(ADMIN_LOCALES[this.language.current()], { dateStyle: 'medium', timeZone: 'UTC' });
    return trend.days.map(d => ({
      key: d.date, value: d.count,
      label: this.transloco.translate('home.signupBar', { date: day.format(new Date(`${d.date}T00:00:00Z`)), count: d.count }),
    }));
  });

  constructor() {
    this.overviewLoad.pipe(
      tap(() => this.overviewError.set(null)),
      switchMap(() => this.stats.overview().pipe(catchError(e => { this.overviewError.set(this.errors.message(e)); return of(null); }))),
      takeUntilDestroyed(this.destroyRef),
    ).subscribe(o => this.overview.set(o));
    this.trendLoad.pipe(
      tap(() => { this.trend.set(null); this.trendError.set(null); }),
      switchMap(() => this.stats.signups(this.days()).pipe(catchError(e => { this.trendError.set(this.errors.message(e)); return of(null); }))),
      takeUntilDestroyed(this.destroyRef),
    ).subscribe(t => this.trend.set(t));
    this.topLoad.pipe(
      tap(() => this.topError.set(null)),
      switchMap(() => this.stats.topTenants(this.days(), this.topPage()).pipe(catchError(e => { this.topError.set(this.errors.message(e)); return of(null); }))),
      takeUntilDestroyed(this.destroyRef),
    ).subscribe(t => this.top.set(t));
    this.overviewLoad.next();
    this.trendLoad.next();
    this.topLoad.next();
  }

  count(state: SubscriptionState): number | null {
    return this.overview()?.shops.find(s => s.state === state)?.count ?? null;
  }

  /** Suspended shops are a shop state, the rest a subscription state: each opens the Shops list filtered to it. */
  stateLink(state: SubscriptionState): Record<string, string> {
    return state === 'suspended' ? { state: 'suspended' } : { subscription: state };
  }

  setDays(days: Days): void {
    if (days === this.days()) return;
    this.days.set(days);
    this.topPage.set(1);
    this.writeUrl();
    this.trendLoad.next();
    this.top.set(null);
    this.topLoad.next();
  }

  setTopPage(page: number): void {
    this.topPage.set(page);
    this.writeUrl();
    this.topLoad.next();
  }

  retryOverview(): void { this.overviewLoad.next(); }
  retryTrend(): void { this.trendLoad.next(); }
  retryTop(): void { this.topLoad.next(); }

  private daysFromUrl(): Days {
    const days = Number(this.route.snapshot.queryParamMap.get('days'));
    return (STATS_DAY_CHOICES as readonly number[]).includes(days) ? days as Days : STATS_DAY_CHOICES[0];
  }

  private writeUrl(): void {
    this.router.navigate([], {
      relativeTo: this.route, replaceUrl: true,
      queryParams: { days: this.days() === STATS_DAY_CHOICES[0] ? null : this.days(), page: this.topPage() > 1 ? this.topPage() : null },
    });
  }
}
