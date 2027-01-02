import { inject } from '@angular/core';
import { Routes } from '@angular/router';
import { AuthService } from './core/auth/auth.service';
import { ShellComponent } from './shared/components/shell/shell.component';
import { authGuard, screenGuard, temporaryPasswordGuard } from './core/auth/auth.guard';
import { desktopOnlyGuard, desktopSetupGuard } from './core/desktop/desktop.guards';
import { renewPageGuard, subscriptionGuard } from './core/subscription/subscription.guard';
import { landingMatch } from './core/subscription/landing.guard';

export const routes: Routes = [
  {
    path: 'login',
    title: 'auth.login.title',
    // Desktop edition: before this PC has its shop, sign-in sends to setup.
    canActivate: [desktopSetupGuard(false)],
    loadComponent: () => import('./features/auth/login/login.component').then(m => m.LoginComponent)
  },
  {
    path: 'register',
    title: 'auth.register.title',
    // Desktop edition: registering is the first-run setup and runs once per PC.
    canActivate: [desktopSetupGuard(true)],
    loadComponent: () => import('./features/auth/register/register.component').then(m => m.RegisterComponent)
  },
  {
    // Desktop edition only: first run on this PC (new shop, or restore from a backup).
    path: 'setup',
    title: 'setup.title',
    canActivate: [desktopOnlyGuard, desktopSetupGuard(true)],
    loadComponent: () => import('./features/setup/setup.component').then(m => m.SetupComponent)
  },
  {
    // Desktop edition only: the recovery key, right after setup.
    path: 'setup/recovery-key',
    title: 'desktop.recoveryKey.title',
    canActivate: [desktopOnlyGuard, authGuard],
    loadComponent: () => import('./features/setup/recovery-key.component').then(m => m.RecoveryKeyComponent)
  },
  {
    // Desktop edition only: "forgot password" with the recovery key (there's no email).
    path: 'recover-password',
    title: 'desktop.recover.title',
    canActivate: [desktopOnlyGuard],
    loadComponent: () => import('./features/auth/recover-password/recover-password.component').then(m => m.RecoverPasswordComponent)
  },
  {
    // "Forgot password" and the page its emailed link opens: before sign-in, so no guard.
    path: 'forgot-password',
    title: 'auth.forgot.title',
    loadComponent: () => import('./features/auth/forgot-password/forgot-password.component').then(m => m.ForgotPasswordComponent)
  },
  {
    path: 'reset-password',
    title: 'auth.reset.title',
    loadComponent: () => import('./features/auth/reset-password/reset-password.component').then(m => m.ResetPasswordComponent)
  },
  {
    // Outside the shell: a user with a temporary password sees nothing else until it's changed.
    path: 'change-password',
    title: 'nav.changePassword',
    canActivate: [authGuard],
    loadComponent: () => import('./features/auth/change-password/change-password.component').then(m => m.ChangePasswordComponent)
  },
  {
    // Outside the shell: once the subscription has expired, the only page that opens (web edition).
    path: 'subscription/renew',
    title: 'subscription.renew.title',
    canActivate: [authGuard, renewPageGuard],
    loadComponent: () => import('./features/subscription/renew.component').then(m => m.RenewComponent)
  },
  {
    // Web edition, signed out: the public page with the plans and what PMS does. Light: no shell, no till.
    path: '',
    pathMatch: 'full',
    title: 'landing.title',
    canMatch: [landingMatch],
    loadComponent: () => import('./features/landing/landing.component').then(m => m.LandingComponent)
  },
  {
    path: '',
    component: ShellComponent,
    canActivate: [authGuard],
    canActivateChild: [temporaryPasswordGuard, subscriptionGuard, screenGuard],
    children: [
      // The start page depends on the role (the dashboard needs sales figures, a cashier starts at the till).
      { path: '', pathMatch: 'full', redirectTo: () => inject(AuthService).landingRoute() },
      {
        path: 'dashboard',
        title: 'nav.dashboard',
        loadComponent: () => import('./features/dashboard/dashboard.component').then(m => m.DashboardComponent)
      },
      {
        path: 'pos',
        title: 'nav.pos',
        loadComponent: () => import('./features/pos/pos.component').then(m => m.PosComponent)
      },
      {
        path: 'sales',
        title: 'nav.sales',
        loadComponent: () => import('./features/sales/sales.component').then(m => m.SalesComponent)
      },
      {
        path: 'products',
        title: 'nav.products',
        loadComponent: () => import('./features/catalog/products/products.component').then(m => m.ProductsComponent)
      },
      {
        path: 'inventory',
        title: 'nav.inventory',
        loadComponent: () => import('./features/inventory/inventory.component').then(m => m.InventoryComponent)
      },
      {
        path: 'customers',
        title: 'nav.customers',
        loadComponent: () => import('./features/customers/customers.component').then(m => m.CustomersComponent)
      },
      {
        path: 'customers/:id',
        title: 'nav.customers',
        loadComponent: () => import('./features/customers/customer-detail/customer-detail.component').then(m => m.CustomerDetailComponent)
      },
      {
        path: 'reports',
        title: 'nav.reports',
        loadComponent: () => import('./features/reports/reports.component').then(m => m.ReportsComponent)
      },
      {
        path: 'purchases',
        title: 'nav.purchases',
        loadComponent: () => import('./features/purchases/purchases.component').then(m => m.PurchasesComponent)
      },
      {
        path: 'purchases/new',
        title: 'nav.purchases',
        loadComponent: () => import('./features/purchases/po-editor/po-editor.component').then(m => m.PoEditorComponent)
      },
      {
        // A supplier's invoice for goods already in hand: the editor, received in full on save.
        path: 'purchases/invoice',
        title: 'nav.purchases',
        data: { mode: 'invoice' },
        loadComponent: () => import('./features/purchases/po-editor/po-editor.component').then(m => m.PoEditorComponent)
      },
      {
        path: 'purchases/:id/edit',
        title: 'nav.purchases',
        loadComponent: () => import('./features/purchases/po-editor/po-editor.component').then(m => m.PoEditorComponent)
      },
      {
        path: 'purchases/:id',
        title: 'nav.purchases',
        loadComponent: () => import('./features/purchases/po-detail/po-detail.component').then(m => m.PoDetailComponent)
      },
      {
        path: 'suppliers',
        title: 'nav.suppliers',
        loadComponent: () => import('./features/suppliers/suppliers.component').then(m => m.SuppliersComponent)
      },
      {
        path: 'pricing',
        title: 'nav.pricing',
        loadComponent: () => import('./features/pricing/pricing.component').then(m => m.PricingComponent)
      },
      {
        path: 'returns',
        title: 'nav.returns',
        loadComponent: () => import('./features/returns/returns.component').then(m => m.ReturnsComponent)
      },
      {
        path: 'users',
        title: 'nav.users',
        loadComponent: () => import('./features/management/users/users.component').then(m => m.UsersComponent)
      },
      {
        path: 'settings',
        title: 'nav.settings',
        loadComponent: () => import('./features/management/settings/settings.component').then(m => m.SettingsComponent)
      },
      {
        path: 'categories',
        title: 'nav.categories',
        loadComponent: () => import('./features/management/categories/categories.component').then(m => m.CategoriesComponent)
      },
      {
        path: 'expenses',
        title: 'nav.expenses',
        loadComponent: () => import('./features/management/expenses/expenses.component').then(m => m.ExpensesComponent)
      },
      {
        path: 'stores',
        title: 'nav.stores',
        loadComponent: () => import('./features/management/stores/stores.component').then(m => m.StoresComponent)
      },
    ]
  },
  { path: '**', redirectTo: () => inject(AuthService).landingRoute() }
];
