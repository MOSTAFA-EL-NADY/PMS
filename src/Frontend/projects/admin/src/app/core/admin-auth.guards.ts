import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AdminAuthService } from './admin-auth.service';
import { SignInStep } from './models';

/** Signed in: the panel. Otherwise the sign-in page. */
export const sessionGuard: CanActivateFn = () => {
  const auth = inject(AdminAuthService);
  return auth.isSignedIn() || inject(Router).createUrlTree(['/sign-in']);
};

/** The sign-in page is for someone not signed in yet. */
export const guestGuard: CanActivateFn = () =>
  !inject(AdminAuthService).isSignedIn() || inject(Router).createUrlTree(['/home']);

/** A two-factor page opens only right after the password step that leads to it. */
export const stepGuard = (step: SignInStep): CanActivateFn => () =>
  inject(AdminAuthService).hasStep(step) || inject(Router).createUrlTree(['/sign-in']);
