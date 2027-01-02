import { Component, DestroyRef, OnInit, inject, input, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { TranslocoDirective } from '@jsverse/transloco';
import { Subject, catchError, debounceTime, distinctUntilChanged, of, switchMap, tap } from 'rxjs';
import { ErrorMessageService } from '@pms/core/i18n/error-message.service';
import { DialogDirective } from '@pms/shared/directives/dialog.directive';
import { ADMIN_PAGE_SIZE, MAX_SEARCH, PASSWORD_LINK_MINUTES, SEARCH_DEBOUNCE_MS } from '../../../core/admin-constants';
import { PagedResult, TenantUser } from '../../../core/tenant.models';
import { TenantsApiService } from '../../../core/tenants-api.service';
import { AdminDatePipe } from '../../../shared/admin-date.pipe';
import { AdminPagerComponent } from '../../../shared/admin-pager.component';

type UserAction = { kind: 'disable' | 'enable' | 'link'; user: TenantUser };

/** A shop's users: turn one off or back on, or email them a password link (each asks first). */
@Component({
  selector: 'admin-tenant-users',
  imports: [TranslocoDirective, DialogDirective, AdminDatePipe, AdminPagerComponent],
  templateUrl: './tenant-users.component.html',
  styleUrl: './tenant-users.component.scss',
})
export class TenantUsersComponent implements OnInit {
  private api = inject(TenantsApiService);
  private errors = inject(ErrorMessageService);
  private destroyRef = inject(DestroyRef);

  readonly tenantId = input.required<string>();
  /** A suspended shop's users get no password link (it wouldn't work). */
  readonly suspended = input(false);
  /** Something changed (the shop's figures and timeline reload). */
  readonly changed = output<void>();

  readonly pageSize = ADMIN_PAGE_SIZE;
  readonly maxSearch = MAX_SEARCH;
  readonly linkMinutes = PASSWORD_LINK_MINUTES;
  readonly result = signal<PagedResult<TenantUser> | null>(null);
  readonly error = signal<string | null>(null);
  readonly action = signal<UserAction | null>(null);
  readonly saving = signal(false);
  readonly actionError = signal<string | null>(null);
  /** What the last action did, for the status line. */
  readonly done = signal<{ key: string; name: string } | null>(null);
  search = '';
  page = 1;

  private readonly load$ = new Subject<void>();
  private readonly typing$ = new Subject<string>();

  ngOnInit(): void {
    this.load$.pipe(
      tap(() => this.error.set(null)),
      switchMap(() => this.api.users(this.tenantId(), this.search, this.page)
        .pipe(catchError(e => { this.error.set(this.errors.message(e)); return of(null); }))),
      takeUntilDestroyed(this.destroyRef),
    ).subscribe(r => this.result.set(r));
    this.typing$.pipe(debounceTime(SEARCH_DEBOUNCE_MS), distinctUntilChanged(), takeUntilDestroyed(this.destroyRef))
      .subscribe(s => { this.search = s; this.page = 1; this.load$.next(); });
    this.load$.next();
  }

  onSearch(value: string): void { this.typing$.next(value); }
  setPage(page: number): void { this.page = page; this.load$.next(); }
  retry(): void { this.load$.next(); }

  ask(kind: UserAction['kind'], user: TenantUser): void {
    this.actionError.set(null);
    this.done.set(null);
    this.action.set({ kind, user });
  }

  close(): void { if (!this.saving()) this.action.set(null); }

  confirm(): void {
    const a = this.action();
    if (!a || this.saving()) return;
    this.saving.set(true);
    this.actionError.set(null);
    const finish = (key: string) => {
      this.saving.set(false);
      this.action.set(null);
      this.done.set({ key, name: a.user.username });
      this.changed.emit();
      this.load$.next();
    };
    const fail = (e: unknown) => { this.actionError.set(this.errors.message(e)); this.saving.set(false); };
    if (a.kind === 'link')
      this.api.sendPasswordLink(this.tenantId(), a.user.id).subscribe({ next: () => finish('tenantUsers.done.link'), error: fail });
    else
      this.api.setUserActive(this.tenantId(), a.user.id, a.kind === 'enable')
        .subscribe({ next: () => finish(a.kind === 'enable' ? 'tenantUsers.done.enable' : 'tenantUsers.done.disable'), error: fail });
  }
}
