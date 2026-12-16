import { Component, OnInit, inject, signal } from '@angular/core';
import { TranslocoDirective } from '@jsverse/transloco';
import { LOCALE_PIPES } from '../../../shared/pipes/locale-format.pipes';
import { FormsModule } from '@angular/forms';
import { StaticDataService } from '../../../core/services/static-data.service';
import { StoresApi } from '../../../core/api/organization.api';
import { Store } from '../../../core/models/inventory.models';
import { DialogDirective } from '../../../shared/directives/dialog.directive';
import { ALL_FILTER, FIELD_LENGTHS } from '../../../core/config/app-constants';

/**
 * Users & roles — still a mock screen (real user management is planned): the list is
 * StaticDataService sample data, and creating or editing users is disabled ("coming soon").
 * The add dialog already lists the tenant's real stores.
 */
@Component({ selector:'app-users', standalone:true, imports: [FormsModule, TranslocoDirective, ...LOCALE_PIPES, DialogDirective], templateUrl:'./users.component.html', styleUrl:'./users.component.scss' })
export class UsersComponent implements OnInit {
  private storesApi = inject(StoresApi);

  readonly allFilter = ALL_FILTER;
  readonly lengths = FIELD_LENGTHS;

  searchQuery = '';
  roleFilter: string  = ALL_FILTER;
  showModal   = false;
  /** Role codes → `roles.*` (plus the "all" filter). */
  readonly roles = [ALL_FILTER, 'Admin', 'Manager', 'Cashier'];
  readonly assignableRoles = ['Admin', 'Manager', 'Cashier'];
  stores = signal<Store[]>([]);
  newUser: { name: string; email: string; role: string; storeId: string | null } = UsersComponent.blankUser();

  constructor(public data: StaticDataService) {}

  ngOnInit(): void {
    this.storesApi.list().subscribe({ next: s => this.stores.set(s), error: () => this.stores.set([]) });
  }

  get filtered() {
    const term = this.searchQuery.toLowerCase();
    return this.data.users.filter(u => {
      const matchSearch = !term || u.name.toLowerCase().includes(term) || u.email.toLowerCase().includes(term);
      const matchRole   = this.roleFilter === ALL_FILTER || u.role === this.roleFilter;
      return matchSearch && matchRole;
    });
  }

  roleBadgeClass(r: string) { return ({ Admin:'badge-primary', Manager:'badge-info', Cashier:'badge-success' } as Record<string, string>)[r] ?? ''; }

  openAdd() {
    this.newUser = UsersComponent.blankUser();
    this.showModal = true;
  }

  closeModal() { this.showModal = false; }

  private static blankUser() {
    return { name: '', email: '', role: 'Cashier', storeId: null as string | null };
  }
}
