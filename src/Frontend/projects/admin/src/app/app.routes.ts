import { inject } from '@angular/core';
import { Routes } from '@angular/router';
import { guestGuard, sessionGuard, stepGuard } from './core/admin-auth.guards';
import { AdminAuthService } from './core/admin-auth.service';
import { AdminShellComponent } from './shared/admin-shell/admin-shell.component';

export const routes: Routes = [
  {
    path: 'sign-in',
    title: 'signIn.title',
    canActivate: [guestGuard],
    loadComponent: () => import('./features/sign-in/sign-in.component').then(m => m.SignInComponent),
  },
  {
    path: 'two-factor/setup',
    title: 'twoFactor.setup.title',
    canActivate: [stepGuard('totpSetup')],
    loadComponent: () => import('./features/two-factor/two-factor-setup.component').then(m => m.TwoFactorSetupComponent),
  },
  {
    path: 'two-factor',
    title: 'twoFactor.verify.title',
    canActivate: [stepGuard('totpVerify')],
    loadComponent: () => import('./features/two-factor/two-factor-verify.component').then(m => m.TwoFactorVerifyComponent),
  },
  {
    path: '',
    component: AdminShellComponent,
    canActivate: [sessionGuard],
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'home' },
      {
        path: 'home',
        title: 'home.title',
        loadComponent: () => import('./features/home/home.component').then(m => m.HomeComponent),
      },
      {
        path: 'tenants',
        title: 'tenants.title',
        loadComponent: () => import('./features/tenants/list/tenant-list.component').then(m => m.TenantListComponent),
      },
      {
        path: 'tenants/:id',
        title: 'tenants.detail.title',
        loadComponent: () => import('./features/tenants/detail/tenant-detail.component').then(m => m.TenantDetailComponent),
      },
      {
        path: 'users',
        title: 'userSearch.title',
        loadComponent: () => import('./features/users/user-search.component').then(m => m.UserSearchComponent),
      },
      {
        path: 'payments',
        title: 'payments.title',
        loadComponent: () => import('./features/payments/payments.component').then(m => m.PaymentsComponent),
      },
      {
        path: 'plans',
        title: 'plans.title',
        loadComponent: () => import('./features/plans/plans.component').then(m => m.PlansComponent),
      },
      {
        path: 'settings',
        title: 'platformSettings.title',
        loadComponent: () => import('./features/settings/platform-settings.component').then(m => m.PlatformSettingsComponent),
      },
      {
        path: 'account',
        title: 'account.title',
        loadComponent: () => import('./features/account/account.component').then(m => m.AccountComponent),
      },
    ],
  },
  { path: '**', redirectTo: () => (inject(AdminAuthService).isSignedIn() ? '/home' : '/sign-in') },
];
