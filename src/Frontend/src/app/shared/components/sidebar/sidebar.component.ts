import { Component, DestroyRef, HostListener, computed, inject } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink, RouterLinkActive } from '@angular/router';
import { filter } from 'rxjs';
import { NavDrawerService } from '../shell/nav-drawer.service';
import { DomSanitizer, SafeHtml } from '@angular/platform-browser';
import { TranslocoDirective } from '@jsverse/transloco';
import { AuthService } from '../../../core/auth/auth.service';
import { initialsOf } from '../../utils/initials';

export interface NavItem {
  /** Translation key. */
  label: string;
  route: string;
  badge?: { value: string | number; type: 'primary' | 'error' };
  icon: string;
}

export interface NavGroup {
  /** Translation key. */
  label?: string;
  items: NavItem[];
}

@Component({
  selector: 'app-sidebar',
  standalone: true,
  imports: [RouterLink, RouterLinkActive, TranslocoDirective],
  templateUrl: './sidebar.component.html',
  styleUrl: './sidebar.component.scss'
})
export class SidebarComponent {
  constructor(private sanitizer: DomSanitizer) {}

  private auth = inject(AuthService);
  private router = inject(Router);
  /** Phones: the sidebar is a drawer opened from the topbar's menu button. */
  readonly drawer = inject(NavDrawerService);

  private readonly closeOnNavigate = this.router.events
    .pipe(filter(e => e instanceof NavigationEnd), takeUntilDestroyed(inject(DestroyRef)))
    .subscribe(() => this.drawer.close());

  @HostListener('document:keydown.escape')
  closeDrawer(): void { this.drawer.close(); }

  // The signed-in user, not placeholders. Role is a code translated via `roles.*`.
  readonly storeName = computed(() => this.auth.user()?.tenantName ?? '');
  readonly userName  = computed(() => this.auth.user()?.username ?? '');
  readonly userRole  = computed(() => this.auth.user()?.role ?? '');
  readonly userInitials = computed(() => initialsOf(this.userName()));
  /** Only the screens this user's role opens, and no group left empty. */
  readonly visibleGroups = computed(() => {
    this.auth.user(); // recompute when the user (and so the permissions) changes
    return this.navGroups
      .map(g => ({ ...g, items: g.items.filter(i => this.auth.canOpen(i.route)) }))
      .filter(g => g.items.length);
  });

  logout(): void {
    this.auth.logout();
    this.router.navigate(['/login']);
  }

  private iconPaths: Record<string, string> = {
    dashboard: '<rect x="3" y="3" width="7" height="7" rx="1"/><rect x="14" y="3" width="7" height="7" rx="1"/><rect x="3" y="14" width="7" height="7" rx="1"/><rect x="14" y="14" width="7" height="7" rx="1"/>',
    pos:       '<circle cx="9" cy="21" r="1"/><circle cx="20" cy="21" r="1"/><path d="M1 1h4l2.68 13.39a2 2 0 0 0 2 1.61h9.72a2 2 0 0 0 2-1.61L23 6H6"/>',
    sales:     '<path d="M4 2v20l3-2 3 2 2-2 2 2 3-2 3 2V2l-3 2-3-2-2 2-2-2-3 2z"/><line x1="8" y1="9" x2="16" y2="9"/><line x1="8" y1="13" x2="16" y2="13"/>',
    products:  '<path d="M16.5 9.4l-9-5.19"/><path d="M21 16V8a2 2 0 0 0-1-1.73l-7-4a2 2 0 0 0-2 0l-7 4A2 2 0 0 0 3 8v8a2 2 0 0 0 1 1.73l7 4a2 2 0 0 0 2 0l7-4A2 2 0 0 0 21 16z"/><polyline points="3.27 6.96 12 12.01 20.73 6.96"/><line x1="12" y1="22.08" x2="12" y2="12"/>',
    inventory: '<path d="M22 8.35V20a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2V8.35A2 2 0 0 1 3.26 6.5l8-3.2a2 2 0 0 1 1.48 0l8 3.2A2 2 0 0 1 22 8.35z"/><path d="M6 18h12"/><path d="M6 14h12"/>',
    customers: '<path d="M17 21v-2a4 4 0 0 0-4-4H5a4 4 0 0 0-4 4v2"/><circle cx="9" cy="7" r="4"/><path d="M23 21v-2a4 4 0 0 0-3-3.87"/><path d="M16 3.13a4 4 0 0 1 0 7.75"/>',
    reports:   '<line x1="18" y1="20" x2="18" y2="10"/><line x1="12" y1="20" x2="12" y2="4"/><line x1="6" y1="20" x2="6" y2="14"/>',
    purchases: '<path d="M14 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8z"/><polyline points="14 2 14 8 20 8"/><line x1="16" y1="13" x2="8" y2="13"/><line x1="16" y1="17" x2="8" y2="17"/>',
    suppliers: '<rect x="1" y="3" width="15" height="13"/><polygon points="16 8 20 8 23 11 23 16 16 16 16 8"/><circle cx="5.5" cy="18.5" r="2.5"/><circle cx="18.5" cy="18.5" r="2.5"/>',
    pricing:   '<line x1="19" y1="5" x2="5" y2="19"/><circle cx="6.5" cy="6.5" r="2.5"/><circle cx="17.5" cy="17.5" r="2.5"/>',
    returns:   '<polyline points="1 4 1 10 7 10"/><path d="M3.51 15a9 9 0 1 0 2.13-9.36L1 10"/>',
    users:     '<path d="M17 21v-2a4 4 0 0 0-4-4H5a4 4 0 0 0-4 4v2"/><circle cx="9" cy="7" r="4"/><line x1="23" y1="11" x2="17" y2="11"/><line x1="20" y1="8" x2="20" y2="14"/>',
    categories:'<path d="M20.59 13.41 13 5H5v8l7.59 7.59a2.01 2.01 0 0 0 2.82 0l3.18-3.18a2.01 2.01 0 0 0 0-2.82z"/><line x1="7.5" y1="7.5" x2="7.51" y2="7.5"/>',
    expenses:  '<rect x="2" y="5" width="20" height="14" rx="2"/><line x1="2" y1="10" x2="22" y2="10"/><line x1="6" y1="15" x2="10" y2="15"/>',
    stores:    '<path d="M3 9l1.5-5h15L21 9"/><path d="M4 9v11a1 1 0 0 0 1 1h14a1 1 0 0 0 1-1V9"/><path d="M3 9h18"/><path d="M9 21v-6h6v6"/>',
    settings:  '<circle cx="12" cy="12" r="3"/><path d="M19.4 15a1.65 1.65 0 0 0 .33 1.82l.06.06a2 2 0 0 1-2.83 2.83l-.06-.06a1.65 1.65 0 0 0-1.82-.33 1.65 1.65 0 0 0-1 1.51V21a2 2 0 0 1-4 0v-.09A1.65 1.65 0 0 0 9 19.4a1.65 1.65 0 0 0-1.82.33l-.06.06a2 2 0 0 1-2.83-2.83l.06-.06A1.65 1.65 0 0 0 4.68 15a1.65 1.65 0 0 0-1.51-1H3a2 2 0 0 1 0-4h.09A1.65 1.65 0 0 0 4.6 9a1.65 1.65 0 0 0-.33-1.82l-.06-.06a2 2 0 0 1 2.83-2.83l.06.06A1.65 1.65 0 0 0 9 4.68a1.65 1.65 0 0 0 1-1.51V3a2 2 0 0 1 4 0v.09a1.65 1.65 0 0 0 1 1.51 1.65 1.65 0 0 0 1.82-.33l.06-.06a2 2 0 0 1 2.83 2.83l-.06.06A1.65 1.65 0 0 0 19.4 9a1.65 1.65 0 0 0 1.51 1H21a2 2 0 0 1 0 4h-.09a1.65 1.65 0 0 0-1.51 1z"/>',
  };

  getIconPath(icon: string): SafeHtml {
    return this.sanitizer.bypassSecurityTrustHtml(this.iconPaths[icon] ?? '');
  }

  navGroups: NavGroup[] = [
    {
      items: [
        { label: 'nav.dashboard', route: '/dashboard', icon: 'dashboard' },
        { label: 'nav.pos', route: '/pos',       icon: 'pos' },
        { label: 'nav.sales', route: '/sales',     icon: 'sales' },
        { label: 'nav.products', route: '/products',  icon: 'products' },
        { label: 'nav.inventory', route: '/inventory', icon: 'inventory' },
        { label: 'nav.customers', route: '/customers', icon: 'customers' },
        { label: 'nav.reports', route: '/reports',   icon: 'reports' },
      ]
    },
    {
      label: 'nav.groups.operations',
      items: [
        { label: 'nav.purchases', route: '/purchases',  icon: 'purchases' },
        { label: 'nav.suppliers', route: '/suppliers',  icon: 'suppliers' },
      ]
    },
    {
      label: 'nav.groups.commerce',
      items: [
        { label: 'nav.pricing', route: '/pricing',  icon: 'pricing' },
        { label: 'nav.returns', route: '/returns',  icon: 'returns' },
      ]
    },
    {
      items: [
        { label: 'nav.users', route: '/users',    icon: 'users' },
        { label: 'nav.categories', route: '/categories', icon: 'categories' },
        { label: 'nav.expenses', route: '/expenses', icon: 'expenses' },
        { label: 'nav.stores', route: '/stores',   icon: 'stores' },
        { label: 'nav.settings', route: '/settings', icon: 'settings' },
      ]
    }
  ];
}
