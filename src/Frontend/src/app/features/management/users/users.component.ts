import { LoadErrorComponent } from '../../../shared/components/load-error/load-error.component';
import { Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { Subject, catchError, debounceTime, of, switchMap } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { StoresApi } from '../../../core/api/organization.api';
import { UsersApi } from '../../../core/api/users.api';
import { ACCOUNT_RULES, PAGE_SIZES, UI_TIMINGS } from '../../../core/config/app-constants';
import { ErrorMessageService } from '../../../core/i18n/error-message.service';
import { Store } from '../../../core/models/inventory.models';
import { ROLE_CODES, RoleCode, RoleInfo, UserSummary } from '../../../core/models/user.models';
import { DialogDirective } from '../../../shared/directives/dialog.directive';
import { LOCALE_PIPES } from '../../../shared/pipes/locale-format.pipes';
import { initialsOf } from '../../../shared/utils/initials';
import { UserFormComponent } from './user-form/user-form.component';

type StatusFilter = 'all' | 'active' | 'inactive';
type RoleFilter = 'all' | RoleCode;

/**
 * The organization's users: add with a temporary password, edit, disable, reset the password.
 * Search, filters and paging run on the server. A manager manages cashiers only (the API decides;
 * rows they can't manage come with `canManage: false`).
 */
@Component({
  selector: 'app-users',
  standalone: true,
  imports: [LoadErrorComponent, FormsModule, TranslocoDirective, DialogDirective, UserFormComponent, ...LOCALE_PIPES],
  templateUrl: './users.component.html',
  styleUrl: './users.component.scss',
})
export class UsersComponent implements OnInit {
  private api = inject(UsersApi);
  private storesApi = inject(StoresApi);
  private auth = inject(AuthService);
  private errors = inject(ErrorMessageService);
  private transloco = inject(TranslocoService);
  private destroyRef = inject(DestroyRef);

  readonly roleFilters: RoleFilter[] = ['all', ...ROLE_CODES];
  readonly statuses: StatusFilter[] = ['all', 'active', 'inactive'];
  readonly rules = ACCOUNT_RULES;
  readonly initials = initialsOf;
  readonly myId = computed(() => this.auth.user()?.id);

  users = signal<UserSummary[]>([]);
  totalCount = signal(0);
  page = signal(1);
  loading = signal(false);
  error = signal<string | null>(null);
  /** The roles failed to load (without them nobody can be added): kept apart, so the list's own load doesn't hide it. */
  private rolesError = signal<string | null>(null);
  readonly loadError = computed(() => this.error() ?? this.rolesError());
  readonly pageCount = computed(() => Math.max(1, Math.ceil(this.totalCount() / PAGE_SIZES.users)));

  roles = signal<RoleInfo[]>([]);
  stores = signal<Store[]>([]);
  /** Anyone besides cashiers may be added: only then is the role picker worth a look. */
  readonly canAdd = computed(() => this.roles().some(r => r.assignable));

  search = '';
  role: RoleFilter = 'all';
  status: StatusFilter = 'active';

  /** The user being edited; `null` = adding; `undefined` = dialog closed. */
  editing = signal<UserSummary | null | undefined>(undefined);
  confirmingDisable = signal<UserSummary | null>(null);
  resetting = signal<UserSummary | null>(null);
  resetPassword = '';
  resetError = signal<string | null>(null);
  busy = signal<string | null>(null);
  /** One line after a change ("Password reset for …"), read out to screen readers. */
  notice = signal<string | null>(null);

  private load$ = new Subject<number>();

  ngOnInit(): void {
    this.load$.pipe(
      debounceTime(UI_TIMINGS.listReloadDebounceMs),
      switchMap(page => {
        this.loading.set(true);
        this.error.set(null);
        return this.api.list({
          search: this.search.trim() || undefined,
          role: this.role === 'all' ? undefined : this.role,
          isActive: this.status === 'all' ? undefined : this.status === 'active',
          page,
        }).pipe(catchError(e => { this.error.set(this.errors.message(e)); return of(null); }));
      }),
      takeUntilDestroyed(this.destroyRef),
    ).subscribe(result => {
      this.loading.set(false);
      if (!result) return;
      if (!result.items.length && result.page > 1) { this.load$.next(result.page - 1); return; }
      this.users.set(result.items);
      this.totalCount.set(result.totalCount);
      this.page.set(result.page);
    });
    this.reload();
    this.loadLookups();
  }

  private loadLookups(): void {
    this.api.roles().subscribe({
      next: r => { this.roles.set(r); this.rolesError.set(null); },
      error: e => this.rolesError.set(this.errors.message(e)),
    });
    this.storesApi.list().subscribe({ next: s => this.stores.set(s), error: () => this.stores.set([]) });
  }

  reload(): void { this.load$.next(1); }
  setRole(role: RoleFilter): void { this.role = role; this.reload(); }
  setStatus(status: StatusFilter): void { this.status = status; this.reload(); }

  /** The list, or the roles, failed to load: ask again for the same page, and for the roles and branches. */
  retry(): void { this.loadLookups(); this.load$.next(this.page()); }

  goToPage(page: number): void {
    if (page < 1 || page > this.pageCount()) return;
    this.load$.next(page);
  }

  roleBadge(role: string): string {
    return ({ Admin: 'badge-primary', Manager: 'badge-info', Cashier: 'badge-success' } as Record<string, string>)[role] ?? '';
  }

  openAdd(): void { this.notice.set(null); this.editing.set(null); }
  openEdit(u: UserSummary): void { this.notice.set(null); this.editing.set(u); }
  closeForm(): void { this.editing.set(undefined); }

  saved(u: UserSummary): void {
    const added = this.editing() === null;
    this.closeForm();
    this.notice.set(this.transloco.translate(added ? 'users.notice.added' : 'users.notice.saved', { name: u.username }));
    this.load$.next(added ? 1 : this.page());
  }

  /** Disabling asks first (their open session stops at once); enabling doesn't. */
  toggleActive(u: UserSummary): void {
    if (u.isActive) { this.confirmingDisable.set(u); return; }
    this.setActive(u, true);
  }

  confirmDisable(): void {
    const u = this.confirmingDisable();
    this.confirmingDisable.set(null);
    if (u) this.setActive(u, false);
  }

  private setActive(u: UserSummary, isActive: boolean): void {
    this.busy.set(u.id);
    this.error.set(null);
    this.notice.set(null);
    this.api.setActive(u.id, isActive).subscribe({
      next: saved => {
        this.busy.set(null);
        this.notice.set(this.transloco.translate(isActive ? 'users.notice.enabled' : 'users.notice.disabled', { name: saved.username }));
        this.load$.next(this.page());
      },
      error: e => { this.busy.set(null); this.error.set(this.errors.message(e)); },
    });
  }

  openReset(u: UserSummary): void {
    this.notice.set(null);
    this.resetPassword = '';
    this.resetError.set(null);
    this.resetting.set(u);
  }

  confirmReset(): void {
    const u = this.resetting();
    if (!u) return;
    if (this.resetPassword.length < this.rules.minPasswordLength) {
      this.resetError.set(this.transloco.translate('users.form.passwordTooShort', { min: this.rules.minPasswordLength }));
      return;
    }
    this.busy.set(u.id);
    this.api.resetPassword(u.id, this.resetPassword).subscribe({
      next: saved => {
        this.busy.set(null);
        this.resetting.set(null);
        this.notice.set(this.transloco.translate('users.notice.reset', { name: saved.username }));
        this.load$.next(this.page());
      },
      error: e => { this.busy.set(null); this.resetError.set(this.errors.message(e)); },
    });
  }
}
