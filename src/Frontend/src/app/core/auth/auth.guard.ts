import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthService } from './auth.service';

export const authGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  const router = inject(Router);

  if (auth.isAuthenticated()) return true;

  return router.createUrlTree(['/login']);
};

/**
 * Keeps a user with a temporary password on the change-password page. The API refuses everything
 * else anyway (403 AUTH.PASSWORD_CHANGE_REQUIRED); this spares them a screen full of errors.
 */
export const temporaryPasswordGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  return auth.mustChangePassword() ? inject(Router).createUrlTree(['/change-password']) : true;
};

/**
 * Keeps users on the screens their role opens (`SCREEN_PERMISSIONS`): typing `/reports` as a
 * cashier lands on the till instead of a page of 403s. The API refuses the data anyway.
 */
export const screenGuard: CanActivateFn = route => {
  const auth = inject(AuthService);
  const path = route.routeConfig?.path ?? '';
  if (!path || auth.canOpen('/' + path)) return true;
  return inject(Router).parseUrl(auth.landingRoute());
};
