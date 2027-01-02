import { Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { TranslocoDirective } from '@jsverse/transloco';
import { Subject, debounceTime, switchMap, tap, catchError, of, distinctUntilChanged } from 'rxjs';
import { ErrorMessageService } from '@pms/core/i18n/error-message.service';
import { SortHeaderComponent } from '@pms/shared/components/sort-header/sort-header.component';
import { ADMIN_PAGE_SIZE, MAX_SEARCH, SEARCH_DEBOUNCE_MS } from '../../../core/admin-constants';
import { PagedResult, SUBSCRIPTION_FILTERS, SubscriptionState, TENANT_STATES, TenantListItem, TenantState } from '../../../core/tenant.models';
import { TenantsApiService } from '../../../core/tenants-api.service';
import { AdminDatePipe } from '../../../shared/admin-date.pipe';
import { AdminNumberPipe } from '../../../shared/admin-number.pipe';
import { AdminPagerComponent } from '../../../shared/admin-pager.component';

interface ListState { search: string; state: TenantState | null; subscription: SubscriptionState | null; sort: string; page: number; }

/**
 * Every shop, searched, filtered, sorted and paged by the server. The search, filter, sort and page
 * live in the address, so Back and reload show the same rows.
 */
@Component({
  selector: 'admin-tenant-list',
  imports: [TranslocoDirective, RouterLink, SortHeaderComponent, AdminDatePipe, AdminNumberPipe, AdminPagerComponent],
  templateUrl: './tenant-list.component.html',
  styleUrl: './tenant-list.component.scss',
})
export class TenantListComponent {
  private api = inject(TenantsApiService);
  private errors = inject(ErrorMessageService);
  private route = inject(ActivatedRoute);
  private router = inject(Router);
  private destroyRef = inject(DestroyRef);

  readonly states = TENANT_STATES;
  readonly subscriptionStates = SUBSCRIPTION_FILTERS;
  readonly pageSize = ADMIN_PAGE_SIZE;
  readonly maxSearch = MAX_SEARCH;
  readonly state = signal<ListState>(this.fromUrl());
  readonly result = signal<PagedResult<TenantListItem> | null>(null);
  readonly loading = signal(false);
  readonly error = signal<string | null>(null);

  private readonly load$ = new Subject<ListState>();
  private readonly typing$ = new Subject<string>();

  constructor() {
    this.load$.pipe(
      tap(() => { this.loading.set(true); this.error.set(null); }),
      switchMap(s => this.api.list(s).pipe(catchError(e => { this.error.set(this.errors.message(e)); return of(null); }))),
      takeUntilDestroyed(this.destroyRef),
    ).subscribe(result => { this.result.set(result); this.loading.set(false); });
    this.typing$.pipe(debounceTime(SEARCH_DEBOUNCE_MS), distinctUntilChanged(), takeUntilDestroyed(this.destroyRef))
      .subscribe(search => this.update({ search, page: 1 }));
    this.load$.next(this.state());
  }

  onSearch(value: string): void { this.typing$.next(value); }
  setState(state: TenantState | null): void { this.update({ state, page: 1 }); }
  setSort(sort: string): void { this.update({ sort, page: 1 }); }
  setSubscription(value: string): void {
    this.update({ subscription: SUBSCRIPTION_FILTERS.includes(value as SubscriptionState) ? value as SubscriptionState : null, page: 1 });
  }
  setPage(page: number): void { this.update({ page }); }
  retry(): void { this.load$.next(this.state()); }

  private update(change: Partial<ListState>): void {
    const next = { ...this.state(), ...change };
    this.state.set(next);
    void this.router.navigate([], {
      relativeTo: this.route, replaceUrl: true,
      queryParams: { q: next.search || null, state: next.state, subscription: next.subscription, sort: next.sort || null, page: next.page > 1 ? next.page : null },
    });
    this.load$.next(next);
  }

  private fromUrl(): ListState {
    const p = this.route.snapshot.queryParamMap;
    const state = p.get('state');
    const page = Number(p.get('page'));
    return {
      search: p.get('q') ?? '',
      state: TENANT_STATES.includes(state as TenantState) ? state as TenantState : null,
      subscription: SUBSCRIPTION_FILTERS.includes(p.get('subscription') as SubscriptionState) ? p.get('subscription') as SubscriptionState : null,
      sort: p.get('sort') ?? '',
      page: Number.isInteger(page) && page > 1 ? page : 1,
    };
  }
}
