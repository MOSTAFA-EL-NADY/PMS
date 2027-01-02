import { Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router } from '@angular/router';
import { TranslocoDirective } from '@jsverse/transloco';
import { Subject, catchError, debounceTime, distinctUntilChanged, of, switchMap, tap } from 'rxjs';
import { ErrorMessageService } from '@pms/core/i18n/error-message.service';
import { ADMIN_PAGE_SIZE, MAX_SEARCH, SEARCH_DEBOUNCE_MS } from '../../core/admin-constants';
import { PAYMENT_STATUSES, PagedResult, PaymentStatus, PaymentsSummary, PlatformPayment } from '../../core/tenant.models';
import { TenantsApiService } from '../../core/tenants-api.service';
import { AdminMoneyPipe } from '../../shared/admin-money.pipe';
import { AdminNumberPipe } from '../../shared/admin-number.pipe';
import { AdminPagerComponent } from '../../shared/admin-pager.component';
import { PaymentTableComponent } from './payment-table.component';

/** `all` in the address: every status. Without a status the screen opens on the ones that wait. */
const ALL = 'all';
interface ListState { status: PaymentStatus | null; search: string; sort: string; page: number; }

/**
 * Every shop's subscription payments: the ones waiting for a decision first (the screen opens on
 * them), then any status. The figures on top cover every shop, from the server. The filter, search,
 * sort and page live in the address.
 */
@Component({
  selector: 'admin-payments',
  imports: [TranslocoDirective, AdminMoneyPipe, AdminNumberPipe, AdminPagerComponent, PaymentTableComponent],
  template: `
    <ng-container *transloco="let t">
      <header class="list-head">
        <div>
          <h1 class="page-title">{{ t('payments.title') }}</h1>
          <p class="list-sub" aria-live="polite">
            @if (result(); as r) { {{ t('payments.count', { count: (r.totalCount | adminNumber) }) }} } @else { &nbsp; }
          </p>
        </div>
      </header>

      <section class="figures" [attr.aria-label]="t('payments.figures')">
        <div class="card figure">
          <span class="figure-label">{{ t('payments.summary.pending') }}</span>
          <span class="figure-value" data-testid="pending-count">{{ summary() ? (summary()!.pendingCount | adminNumber) : '—' }}</span>
        </div>
        <div class="card figure">
          <span class="figure-label">{{ t('payments.summary.confirmed', { days: (summary()?.recentDays ?? 0) | adminNumber }) }}</span>
          <span class="figure-value" data-testid="confirmed-count">{{ summary() ? (summary()!.confirmedRecentCount | adminNumber) : '—' }}</span>
        </div>
        <div class="card figure">
          <span class="figure-label">{{ t('payments.summary.total', { days: (summary()?.recentDays ?? 0) | adminNumber }) }}</span>
          <span class="figure-value" data-testid="confirmed-total">
            @if (summary(); as s) {
              @for (total of s.confirmedRecentTotals; track total.currencyCode) { <span class="total">{{ total.amount | adminMoney: total.currencyCode }}</span> }
              @empty { {{ 0 | adminNumber }} }
            } @else { — }
          </span>
        </div>
      </section>

      <div class="list-tools">
        <label class="search-bar list-search">
          <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true"><circle cx="11" cy="11" r="7"/><path d="M21 21l-4.3-4.3"/></svg>
          <span class="visually-hidden">{{ t('payments.search') }}</span>
          <input type="search" [value]="state().search" (input)="onSearch($any($event.target).value)"
                 [placeholder]="t('payments.searchPlaceholder')" [attr.maxlength]="maxSearch" dir="auto" data-testid="payment-search">
        </label>
        <div class="list-filters" role="group" [attr.aria-label]="t('payments.statusFilter')">
          @for (s of statuses; track s) {
            <button type="button" class="filter-pill" [class.active]="state().status === s" [attr.aria-pressed]="state().status === s"
                    (click)="setStatus(s)" [attr.data-testid]="'status-' + s">{{ t('payments.status.' + s) }}</button>
          }
          <button type="button" class="filter-pill" [class.active]="state().status === null" [attr.aria-pressed]="state().status === null"
                  (click)="setStatus(null)" data-testid="status-all">{{ t('payments.allStatuses') }}</button>
        </div>
      </div>

      <section class="card list-card" [attr.aria-busy]="loading()">
        @if (error(); as message) {
          <div class="empty-state error" role="alert">
            <div>{{ message }}</div>
            <button type="button" class="btn-ghost retry" (click)="retry()">{{ t('common.tryAgain') }}</button>
          </div>
        } @else if (result(); as r) {
          @if (r.items.length === 0) {
            <p class="empty-state">{{ state().status === 'pending' && !state().search ? t('payments.nonePending') : t('payments.none') }}</p>
          } @else {
            <admin-payment-table [rows]="r.items" [sort]="state().sort" (sortChange)="setSort($event)" (decided)="onDecided($event)" />
            <admin-pager [page]="r.page" [total]="r.totalCount" [pageSize]="pageSize" (pageChange)="setPage($event)" />
          }
        } @else {
          <p class="empty-state" role="status">{{ t('common.loading') }}</p>
        }
      </section>
      @if (done(); as key) { <div class="auth-success done" role="status" data-testid="payment-done">{{ t(key) }}</div> }
    </ng-container>
  `,
  styles: [`
    .list-head { display: flex; align-items: flex-end; justify-content: space-between; gap: 16px; margin-block-end: 20px; }
    .list-sub { margin-block-start: 6px; font-size: 14px; color: var(--text-muted); }
    .figures { display: grid; grid-template-columns: repeat(auto-fit, minmax(200px, 1fr)); gap: 12px; margin-block-end: 20px; }
    .figure { display: grid; gap: 6px; padding: 16px; }
    .figure-label { color: var(--text-secondary); font-size: 13px; }
    .figure-value { font-size: 24px; font-weight: 700; display: flex; flex-wrap: wrap; gap: 4px 12px; }
    .list-tools { display: flex; flex-wrap: wrap; gap: 12px 20px; align-items: center; margin-block-end: 16px; }
    .list-search { flex: 1 1 280px; max-inline-size: 420px; height: 40px; }
    .list-filters { display: flex; gap: 8px; flex-wrap: wrap; }
    .list-card { overflow: hidden; }
    .retry { margin-block-start: 8px; }
    .done { margin-block-start: 12px; }
  `],
})
export class PaymentsComponent {
  private api = inject(TenantsApiService);
  private errors = inject(ErrorMessageService);
  private route = inject(ActivatedRoute);
  private router = inject(Router);
  private destroyRef = inject(DestroyRef);

  readonly statuses = PAYMENT_STATUSES;
  readonly pageSize = ADMIN_PAGE_SIZE;
  readonly maxSearch = MAX_SEARCH;
  readonly state = signal<ListState>(this.fromUrl());
  readonly result = signal<PagedResult<PlatformPayment> | null>(null);
  readonly summary = signal<PaymentsSummary | null>(null);
  readonly loading = signal(false);
  readonly error = signal<string | null>(null);
  readonly done = signal<string | null>(null);

  private readonly load$ = new Subject<ListState>();
  private readonly typing$ = new Subject<string>();

  constructor() {
    this.load$.pipe(
      tap(() => { this.loading.set(true); this.error.set(null); }),
      switchMap(s => this.api.payments(s).pipe(catchError(e => { this.error.set(this.errors.message(e)); return of(null); }))),
      takeUntilDestroyed(this.destroyRef),
    ).subscribe(result => { this.result.set(result); this.loading.set(false); });
    this.typing$.pipe(debounceTime(SEARCH_DEBOUNCE_MS), distinctUntilChanged(), takeUntilDestroyed(this.destroyRef))
      .subscribe(search => this.update({ search, page: 1 }));
    this.load$.next(this.state());
    this.loadSummary();
  }

  onSearch(value: string): void { this.typing$.next(value); }
  setStatus(status: PaymentStatus | null): void { this.update({ status, page: 1 }); }
  setSort(sort: string): void { this.update({ sort, page: 1 }); }
  setPage(page: number): void { this.update({ page }); }
  retry(): void { this.load$.next(this.state()); this.loadSummary(); }

  onDecided(p: PlatformPayment): void {
    this.done.set(p.status === 'confirmed' ? 'payments.confirm.done' : 'payments.reject.done');
    this.load$.next(this.state());
    this.loadSummary();
  }

  private loadSummary(): void {
    this.api.paymentsSummary().subscribe({ next: s => this.summary.set(s), error: () => this.summary.set(null) });
  }

  private update(change: Partial<ListState>): void {
    const next = { ...this.state(), ...change };
    this.state.set(next);
    void this.router.navigate([], {
      relativeTo: this.route, replaceUrl: true,
      queryParams: {
        status: next.status === 'pending' ? null : (next.status ?? ALL),
        q: next.search || null, sort: next.sort || null, page: next.page > 1 ? next.page : null,
      },
    });
    this.load$.next(next);
  }

  private fromUrl(): ListState {
    const p = this.route.snapshot.queryParamMap;
    const status = p.get('status');
    const page = Number(p.get('page'));
    return {
      status: status === ALL ? null : PAYMENT_STATUSES.includes(status as PaymentStatus) ? status as PaymentStatus : 'pending',
      search: p.get('q') ?? '',
      sort: p.get('sort') ?? '',
      page: Number.isInteger(page) && page > 1 ? page : 1,
    };
  }
}
