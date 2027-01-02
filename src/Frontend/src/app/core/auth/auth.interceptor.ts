import { HttpInterceptorFn, HttpErrorResponse } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, throwError } from 'rxjs';
import { AuthService } from './auth.service';
import { RENEW_ROUTE, SUBSCRIPTION_EXPIRED } from '../subscription/subscription.models';

/** 401 codes that end the session for a reason the login page explains (`errors.AUTH.*`). */
export const SIGN_OUT_REASONS = ['AUTH.USER_DISABLED', 'AUTH.SESSION_CHANGED', 'AUTH.TENANT_SUSPENDED'] as const;
const PASSWORD_CHANGE_REQUIRED = 'AUTH.PASSWORD_CHANGE_REQUIRED';
const FORBIDDEN = 'AUTH.FORBIDDEN';

const errorCode = (error: HttpErrorResponse): string | undefined =>
  (error.error as { errors?: { code?: string }[] } | null)?.errors?.[0]?.code;

/**
 * Attaches the bearer token. On 401 (expired/invalid token, disabled user, suspended business, password changed
 * elsewhere) it signs out and goes to /login, with the reason when there is one; on 403
 * AUTH.PASSWORD_CHANGE_REQUIRED it sends the user to change their temporary password; on 403
 * AUTH.FORBIDDEN it reloads the user's permissions (no sign-out; the screen shows the message); on 403
 * SUBSCRIPTION.EXPIRED (the subscription ran out while a screen was open) it goes to the renewal page.
 */
export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const auth = inject(AuthService);
  const router = inject(Router);
  const token = auth.token;

  const request = token
    ? req.clone({ setHeaders: { Authorization: `Bearer ${token}` } })
    : req;

  return next(request).pipe(
    catchError((error: HttpErrorResponse) => {
      const code = errorCode(error);
      // A wrong password at sign-in is the login page's own error, not a session ending.
      if (error.status === 401 && token) {
        auth.logout();
        const reason = SIGN_OUT_REASONS.find(r => r === code);
        router.navigate(['/login'], reason ? { queryParams: { reason } } : {});
      } else if (error.status === 403 && code === PASSWORD_CHANGE_REQUIRED) {
        auth.markPasswordChangeRequired();
        router.navigate(['/change-password']);
      } else if (error.status === 403 && code === SUBSCRIPTION_EXPIRED) {
        auth.markSubscriptionExpired();
        router.navigateByUrl(RENEW_ROUTE);
      } else if (error.status === 403 && code === FORBIDDEN) {
        // The screen shows the translated refusal itself; bring the menu and buttons up to date.
        auth.refreshAfterRefusal();
      }
      return throwError(() => error);
    })
  );
};
