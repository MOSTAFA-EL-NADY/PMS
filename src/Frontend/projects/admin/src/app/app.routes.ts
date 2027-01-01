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
        path: 'account',
        title: 'account.title',
        loadComponent: () => import('./features/account/account.component').then(m => m.AccountComponent),
      },
    ],
  },
  { path: '**', redirectTo: () => (inject(AdminAuthService).isSignedIn() ? '/home' : '/sign-in') },
];
