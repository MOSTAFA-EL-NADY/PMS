import { Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { TranslocoDirective } from '@jsverse/transloco';
import { Subject, catchError, debounceTime, distinctUntilChanged, of, switchMap } from 'rxjs';
import { ErrorMessageService } from '@pms/core/i18n/error-message.service';
import { ADMIN_PAGE_SIZE, MAX_SEARCH, MIN_USER_SEARCH, SEARCH_DEBOUNCE_MS } from '../../core/admin-constants';
import { FoundUser, PagedResult } from '../../core/tenant.models';
import { TenantsApiService } from '../../core/tenants-api.service';
import { AdminPagerComponent } from '../../shared/admin-pager.component';

/** Finds a user by email across every shop, for the call from someone who doesn't know their shop's name. */
@Component({
  selector: 'admin-user-search',
  imports: [TranslocoDirective, RouterLink, AdminPagerComponent],
  templateUrl: './user-search.component.html',
  styleUrl: './user-search.component.scss',
})
export class UserSearchComponent {
  private api = inject(TenantsApiService);
  private errors = inject(ErrorMessageService);
  private route = inject(ActivatedRoute);
  private router = inject(Router);
  private destroyRef = inject(DestroyRef);

  readonly minLength = MIN_USER_SEARCH;
  readonly maxSearch = MAX_SEARCH;
  readonly pageSize = ADMIN_PAGE_SIZE;
  readonly email = signal(this.route.snapshot.queryParamMap.get('email') ?? '');
  readonly result = signal<PagedResult<FoundUser> | null>(null);
  readonly error = signal<string | null>(null);
  page = 1;

  private readonly search$ = new Subject<string>();
  private readonly load$ = new Subject<void>();

  constructor() {
    this.load$.pipe(
      switchMap(() => this.email().trim().length < MIN_USER_SEARCH
        ? of(null)
        : this.api.searchUsers(this.email().trim(), this.page).pipe(catchError(e => { this.error.set(this.errors.message(e)); return of(null); }))),
      takeUntilDestroyed(this.destroyRef),
    ).subscribe(r => this.result.set(r));
    this.search$.pipe(debounceTime(SEARCH_DEBOUNCE_MS), distinctUntilChanged(), takeUntilDestroyed(this.destroyRef)).subscribe(value => {
      this.email.set(value);
      this.page = 1;
      this.error.set(null);
      void this.router.navigate([], { relativeTo: this.route, replaceUrl: true, queryParams: { email: value.trim() || null } });
      this.load$.next();
    });
    this.load$.next();
  }

  onInput(value: string): void { this.search$.next(value); }
  setPage(page: number): void { this.page = page; this.load$.next(); }
  retry(): void { this.error.set(null); this.load$.next(); }
  tooShort(): boolean { return this.email().trim().length < MIN_USER_SEARCH; }
}
