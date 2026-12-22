import { inject } from '@angular/core';
import { Routes } from '@angular/router';
import { AuthService } from './core/auth/auth.service';
import { ShellComponent } from './shared/components/shell/shell.component';
import { authGuard, screenGuard, temporaryPasswordGuard } from './core/auth/auth.guard';
import { desktopOnlyGuard, desktopSetupGuard } from './core/desktop/desktop.guards';

export const routes: Routes = [
  {
    path: 'login',
    // Desktop edition: before this PC has its shop, sign-in sends to setup.
    canActivate: [desktopSetupGuard(false)],
    loadComponent: () => import('./features/auth/login/login.component').then(m => m.LoginComponent)
  },
  {
    path: 'register',
    // Desktop edition: registering is the first-run setup and runs once per PC.
    canActivate: [desktopSetupGuard(true)],
    loadComponent: () => import('./features/auth/register/register.component').then(m => m.RegisterComponent)
  },
  {
    // Desktop edition only: first run on this PC (new shop, or restore from a backup).
    path: 'setup',
    canActivate: [desktopOnlyGuard, desktopSetupGuard(true)],
    loadComponent: () => import('./features/setup/setup.component').then(m => m.SetupComponent)
  },
  {
    // Desktop edition only: the recovery key, right after setup.
    path: 'setup/recovery-key',
    canActivate: [desktopOnlyGuard, authGuard],
    loadComponent: () => import('./features/setup/recovery-key.component').then(m => m.RecoveryKeyComponent)
  },
  {
    // Desktop edition only: "forgot password" with the recovery key (there's no email).
    path: 'recover-password',
    canActivate: [desktopOnlyGuard],
    loadComponent: () => import('./features/auth/recover-password/recover-password.component').then(m => m.RecoverPasswordComponent)
  },
  {
    // "Forgot password" and the page its emailed link opens: before sign-in, so no guard.
    path: 'forgot-password',
    loadComponent: () => import('./features/auth/forgot-password/forgot-password.component').then(m => m.ForgotPasswordComponent)
  },
  {
    path: 'reset-password',
    loadComponent: () => import('./features/auth/reset-password/reset-password.component').then(m => m.ResetPasswordComponent)
  },
  {
    // Outside the shell: a user with a temporary password sees nothing else until it's changed.
    path: 'change-password',
    canActivate: [authGuard],
    loadComponent: () => import('./features/auth/change-password/change-password.component').then(m => m.ChangePasswordComponent)
  },
  {
    path: '',
    component: ShellComponent,
    canActivate: [authGuard],
    canActivateChild: [temporaryPasswordGuard, screenGuard],
    children: [
      // The start page depends on the role (the dashboard needs sales figures, a cashier starts at the till).
      { path: '', pathMatch: 'full', redirectTo: () => inject(AuthService).landingRoute() },
      {
        path: 'dashboard',
        loadComponent: () => import('./features/dashboard/dashboard.component').then(m => m.DashboardComponent)
      },
      {
        path: 'pos',
        loadComponent: () => import('./features/pos/pos.component').then(m => m.PosComponent)
      },
      {
        path: 'sales',
        loadComponent: () => import('./features/sales/sales.component').then(m => m.SalesComponent)
      },
      {
        path: 'products',
        loadComponent: () => import('./features/catalog/products/products.component').then(m => m.ProductsComponent)
      },
      {
        path: 'inventory',
        loadComponent: () => import('./features/inventory/inventory.component').then(m => m.InventoryComponent)
      },
      {
        path: 'customers',
        loadComponent: () => import('./features/customers/customers.component').then(m => m.CustomersComponent)
      },
      {
        path: 'customers/:id',
        loadComponent: () => import('./features/customers/customer-detail/customer-detail.component').then(m => m.CustomerDetailComponent)
      },
      {
        path: 'reports',
        loadComponent: () => import('./features/reports/reports.component').then(m => m.ReportsComponent)
      },
      {
        path: 'purchases',
        loadComponent: () => import('./features/purchases/purchases.component').then(m => m.PurchasesComponent)
      },
      {
        path: 'purchases/new',
        loadComponent: () => import('./features/purchases/po-editor/po-editor.component').then(m => m.PoEditorComponent)
      },
      {
        // A supplier's invoice for goods already in hand: the editor, received in full on save.
        path: 'purchases/invoice',
        data: { mode: 'invoice' },
        loadComponent: () => import('./features/purchases/po-editor/po-editor.component').then(m => m.PoEditorComponent)
      },
      {
        path: 'purchases/:id/edit',
        loadComponent: () => import('./features/purchases/po-editor/po-editor.component').then(m => m.PoEditorComponent)
      },
      {
        path: 'purchases/:id',
        loadComponent: () => import('./features/purchases/po-detail/po-detail.component').then(m => m.PoDetailComponent)
      },
      {
        path: 'suppliers',
        loadComponent: () => import('./features/suppliers/suppliers.component').then(m => m.SuppliersComponent)
      },
      {
        path: 'pricing',
        loadComponent: () => import('./features/pricing/pricing.component').then(m => m.PricingComponent)
      },
      {
        path: 'returns',
        loadComponent: () => import('./features/returns/returns.component').then(m => m.ReturnsComponent)
      },
      {
        path: 'users',
        loadComponent: () => import('./features/management/users/users.component').then(m => m.UsersComponent)
      },
      {
        path: 'settings',
        loadComponent: () => import('./features/management/settings/settings.component').then(m => m.SettingsComponent)
      },
      {
        path: 'categories',
        loadComponent: () => import('./features/management/categories/categories.component').then(m => m.CategoriesComponent)
      },
      {
        path: 'expenses',
        loadComponent: () => import('./features/management/expenses/expenses.component').then(m => m.ExpensesComponent)
      },
      {
        path: 'stores',
        loadComponent: () => import('./features/management/stores/stores.component').then(m => m.StoresComponent)
      },
    ]
  },
  { path: '**', redirectTo: () => inject(AuthService).landingRoute() }
];
