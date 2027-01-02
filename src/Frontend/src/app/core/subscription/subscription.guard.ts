import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthService } from '../auth/auth.service';
import { RENEW_ROUTE } from './subscription.models';

/**
 * Once the shop's subscription has expired (grace days included), every screen leads to the renewal
 * and support page. The API refuses their data anyway (403 SUBSCRIPTION.EXPIRED); this spares the
 * user a screen full of errors. The state comes from `/me`, which the shell reloads on every start.
 */
export const subscriptionGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  return auth.subscriptionExpired() ? inject(Router).parseUrl(RENEW_ROUTE) : true;
};

/** The renewal page is for an expired subscription only: otherwise it goes to the user's start page. */
export const renewPageGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  return auth.subscriptionExpired() ? true : inject(Router).parseUrl(auth.landingRoute());
};
