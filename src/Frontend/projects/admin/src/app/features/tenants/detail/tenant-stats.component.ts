import { Component, DestroyRef, computed, inject, input, signal } from '@angular/core';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { catchError, combineLatest, of, switchMap, tap } from 'rxjs';
import { ErrorMessageService } from '@pms/core/i18n/error-message.service';
import { AdminLanguageService } from '../../../core/admin-language.service';
import { TENANT_STATS_DAY_CHOICES } from '../../../core/admin-constants';
import { StatsApiService } from '../../../core/stats-api.service';
import { TenantStats } from '../../../core/stats.models';
import { AdminBarChartComponent, ChartBar } from '../../../shared/admin-bar-chart.component';
import { ADMIN_LOCALES, AdminDatePipe } from '../../../shared/admin-date.pipe';
import { AdminDayPipe } from '../../../shared/admin-day.pipe';
import { AdminMoneyPipe } from '../../../shared/admin-money.pipe';
import { AdminNumberPipe } from '../../../shared/admin-number.pipe';
import { AdminPercentPipe } from '../../../shared/admin-percent.pipe';

type Days = (typeof TENANT_STATS_DAY_CHOICES)[number];

/** One shop's sales over the last 30 or 90 of its own days, against the same number of days before. */
@Component({
  selector: 'admin-tenant-stats',
  imports: [TranslocoDirective, AdminBarChartComponent, AdminDatePipe, AdminDayPipe, AdminMoneyPipe, AdminNumberPipe, AdminPercentPipe],
  template: `
    <ng-container *transloco="let t">
      <section class="stats" aria-labelledby="sales-heading" [attr.aria-busy]="!stats() && !error()">
        <div class="stats-head">
          <h2 class="stats-title" id="sales-heading">{{ t('tenantStats.title') }}</h2>
          <div class="period" role="group" [attr.aria-label]="t('home.period')">
            @for (d of dayChoices; track d) {
              <button type="button" class="filter-pill" [class.active]="days() === d" [attr.aria-pressed]="days() === d" (click)="days.set(d)"
                      [attr.data-testid]="'tenant-days-' + d">{{ t('home.days', { days: (d | adminNumber) }) }}</button>
            }
          </div>
        </div>
        @if (error(); as message) {
          <div class="empty-state error" role="alert">
            <div>{{ message }}</div>
            <button type="button" class="btn-ghost retry" (click)="reload.set(reload() + 1)">{{ t('common.tryAgain') }}</button>
          </div>
        } @else if (stats(); as s) {
          <div class="figures">
            <div class="figure" data-testid="tenant-orders">
              <span class="figure-label">{{ t('tenantStats.orders') }}</span>
              <span class="figure-value">{{ s.orders | adminNumber }}</span>
              <span class="figure-sub">{{ changeText(s.ordersChangePercent, (s.ordersBefore | adminNumber)) }}</span>
            </div>
            <div class="figure" data-testid="tenant-amount">
              <span class="figure-label">{{ t('tenantStats.amount') }}</span>
              <span class="figure-value">{{ s.amount | adminMoney: s.currencyCode }}</span>
              <span class="figure-sub">{{ changeText(s.amountChangePercent, (s.amountBefore | adminMoney: s.currencyCode)) }}</span>
            </div>
            <div class="figure" data-testid="tenant-average">
              <span class="figure-label">{{ t('tenantStats.average') }}</span>
              <span class="figure-value">{{ s.averageSale | adminMoney: s.currencyCode }}</span>
            </div>
            <div class="figure">
              <span class="figure-label">{{ t('tenants.detail.lastSale') }}</span>
              <span class="figure-value small">{{ s.lastSaleAt | adminDate }}</span>
            </div>
          </div>
          <admin-bar-chart [bars]="bars()" [title]="t('tenantStats.chart')"
                           [firstLabel]="s.daily[0].date | adminDay: 'short'" [lastLabel]="s.daily[s.daily.length - 1].date | adminDay: 'short'" />
          <p class="note">{{ t('tenantStats.zone', { zone: s.timeZone }) }}</p>
        } @else {
          <p class="empty-state" role="status">{{ t('common.loading') }}</p>
        }
      </section>
    </ng-container>`,
  styles: [`
    .stats { margin-block-start: 24px; }
    .stats-head { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 12px; margin-block-end: 12px; }
    .stats-title { font-size: 15px; font-weight: 600; color: var(--text-secondary); }
    .period { display: flex; gap: 8px; }
    .figures { display: grid; grid-template-columns: repeat(auto-fit, minmax(180px, 1fr)); gap: 12px; margin-block-end: 18px; }
    .figure { display: grid; gap: 4px; }
    .figure-label { color: var(--text-secondary); font-size: 13px; }
    .figure-value { font-size: 22px; font-weight: 700; }
    .figure-value.small { font-size: 15px; }
    .figure-sub { font-size: 12px; color: var(--text-muted); }
    .note { margin-block-start: 10px; font-size: 12px; color: var(--text-muted); }
    .retry { margin-block-start: 8px; }`],
})
export class TenantStatsComponent {
  private api = inject(StatsApiService);
  private errors = inject(ErrorMessageService);
  private transloco = inject(TranslocoService);
  private language = inject(AdminLanguageService);

  readonly tenantId = input.required<string>();
  readonly dayChoices = TENANT_STATS_DAY_CHOICES;
  readonly days = signal<Days>(TENANT_STATS_DAY_CHOICES[0]);
  readonly reload = signal(0);
  readonly stats = signal<TenantStats | null>(null);
  readonly error = signal<string | null>(null);

  private readonly percent = new AdminPercentPipe();

  readonly bars = computed<ChartBar[]>(() => {
    const s = this.stats();
    if (!s) return [];
    const locale = ADMIN_LOCALES[this.language.current()];
    const day = new Intl.DateTimeFormat(locale, { dateStyle: 'medium', timeZone: 'UTC' });
    const money = new Intl.NumberFormat(locale, { style: 'currency', currency: s.currencyCode });
    return s.daily.map(d => ({
      key: d.date, value: d.amount,
      label: this.transloco.translate('tenantStats.bar', { date: day.format(new Date(`${d.date}T00:00:00Z`)), count: d.orders, amount: money.format(d.amount) }),
    }));
  });

  constructor() {
    combineLatest([toObservable(this.tenantId), toObservable(this.days), toObservable(this.reload)]).pipe(
      tap(() => { this.stats.set(null); this.error.set(null); }),
      switchMap(([id, days]) => this.api.tenant(id, days).pipe(catchError(e => { this.error.set(this.errors.message(e)); return of(null); }))),
      takeUntilDestroyed(inject(DestroyRef)),
    ).subscribe(s => this.stats.set(s));
  }

  changeText(percent: number | null, before: string): string {
    return percent === null
      ? this.transloco.translate('tenantStats.noneBefore')
      : this.transloco.translate('home.change', { percent: this.percent.transform(percent), before });
  }
}
