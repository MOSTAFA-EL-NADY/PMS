import { Component, OnInit, computed, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { UsersApi } from '../../../../core/api/users.api';
import { ACCOUNT_RULES, FIELD_LENGTHS } from '../../../../core/config/app-constants';
import { ErrorMessageService } from '../../../../core/i18n/error-message.service';
import { SUPPORTED_LANGUAGES } from '../../../../core/i18n/language.service';
import { AppLanguage } from '../../../../core/models/auth.models';
import { Store } from '../../../../core/models/inventory.models';
import { PERMISSION_GROUPS, RoleCode, RoleInfo, UserSummary, roleNeedsStore } from '../../../../core/models/user.models';
import { DialogDirective } from '../../../../shared/directives/dialog.directive';
import { DirtyGuard, UnsavedHintComponent } from '../../../../shared/utils/dirty-guard';
import { LOCALE_PIPES } from '../../../../shared/pipes/locale-format.pipes';

type FormField = 'name' | 'email' | 'password' | 'store';

/**
 * Add / edit user. The role is picked from the fixed roles, and the dialog shows what the chosen
 * role may do. A new user gets a temporary password that they replace when they first sign in.
 */
@Component({
  selector: 'app-user-form',
  standalone: true,
  imports: [FormsModule, TranslocoDirective, DialogDirective, UnsavedHintComponent, ...LOCALE_PIPES],
  templateUrl: './user-form.component.html',
  styleUrl: './user-form.component.scss',
})
export class UserFormComponent implements OnInit {
  private api = inject(UsersApi);
  private errors = inject(ErrorMessageService);
  private transloco = inject(TranslocoService);

  /** The user to edit; `null` adds a new one. */
  user = input<UserSummary | null>(null);
  roles = input.required<RoleInfo[]>();
  stores = input.required<Store[]>();

  saved = output<UserSummary>();
  closed = output<void>();

  readonly lengths = FIELD_LENGTHS;
  readonly rules = ACCOUNT_RULES;
  readonly languages = SUPPORTED_LANGUAGES;
  readonly groups = PERMISSION_GROUPS;

  name = '';
  email = '';
  password = '';
  showPassword = false;
  role = signal<RoleCode>('Cashier');
  storeId: string | null = null;
  language: AppLanguage = 'ar';

  saving = signal(false);
  error = signal<string | null>(null);
  errorField = signal<FormField | null>(null);
  readonly guard = new DirtyGuard(() => [this.name, this.email, this.password, this.role(), this.storeId, this.language]);

  /** What the chosen role may do, for the list under the role picker. */
  readonly granted = computed(() => new Set(this.roles().find(r => r.code === this.role())?.permissions ?? []));
  readonly grantedCount = computed(() => this.granted().size);
  readonly totalCount = PERMISSION_GROUPS.reduce((n, g) => n + g.keys.length, 0);
  readonly needsStore = computed(() => roleNeedsStore(this.role()));

  ngOnInit(): void {
    const u = this.user();
    const firstAssignable = this.roles().find(r => r.assignable && r.code === 'Cashier') ?? this.roles().find(r => r.assignable);
    this.name = u?.username ?? '';
    this.email = u?.email ?? '';
    this.role.set(u?.role ?? firstAssignable?.code ?? 'Cashier');
    // A new cashier usually works at the only branch there is.
    this.storeId = u ? u.storeId : (this.stores().length === 1 ? this.stores()[0].id : null);
    this.language = u?.preferredLanguage ?? (this.transloco.getActiveLang() as AppLanguage);
    this.guard.mark();
  }

  /** Roles the signed-in user may give (a manager: cashier only). */
  isSelectable(r: RoleInfo): boolean { return r.assignable; }

  pickRole(code: RoleCode): void { this.role.set(code); }

  dismiss(): void { this.guard.dismiss(() => this.closed.emit()); }

  save(): void {
    this.errorField.set(null);
    this.error.set(null);
    const fail = (field: FormField, key: string) => {
      this.errorField.set(field);
      this.error.set(this.transloco.translate(key, { min: this.rules.minPasswordLength }));
    };
    const existing = this.user();
    if (!this.name.trim()) return fail('name', 'users.form.nameRequired');
    if (!existing && !this.email.trim()) return fail('email', 'users.form.emailRequired');
    if (!existing && this.password.length < this.rules.minPasswordLength) return fail('password', 'users.form.passwordTooShort');
    if (this.needsStore() && !this.storeId) return fail('store', 'errors.USER.STORE_REQUIRED');

    this.saving.set(true);
    const common = { username: this.name.trim(), role: this.role(), storeId: this.storeId, preferredLanguage: this.language };
    const request = existing
      ? this.api.update(existing.id, common)
      : this.api.create({ ...common, email: this.email.trim(), password: this.password });
    request.subscribe({
      next: saved => { this.saving.set(false); this.saved.emit(saved); },
      error: e => { this.saving.set(false); this.error.set(this.errors.message(e)); },
    });
  }
}
