import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, throwError } from 'rxjs';
import { AdminApiService } from './admin-api.service';
import { AdminAuthService } from './admin-auth.service';

/** 401 codes that end the session for a reason the sign-in page explains. */
export const SIGN_OUT_REASONS = ['AUTH.USER_DISABLED', 'AUTH.SESSION_CHANGED'] as const;

/**
 * Adds the admin token to the admin API's requests only. A 401 on a signed-in request (expired
 * token, disabled account, password changed elsewhere) signs out and goes to the sign-in page.
 */
export const adminAuthInterceptor: HttpInterceptorFn = (req, next) => {
  const auth = inject(AdminAuthService);
  const api = inject(AdminApiService);
  const router = inject(Router);
  const token = api.isOwn(req.url) ? auth.token : null;
  const request = token ? req.clone({ setHeaders: { Authorization: `Bearer ${token}` } }) : req;

  return next(request).pipe(catchError((error: HttpErrorResponse) => {
    if (error.status === 401 && token) {
      const code = (error.error as { errors?: { code?: string }[] } | null)?.errors?.[0]?.code;
      auth.signOut();
      const reason = SIGN_OUT_REASONS.find(r => r === code) ?? 'AUTH.INVALID_TOKEN';
      void router.navigate(['/sign-in'], { queryParams: { reason } });
    }
    return throwError(() => error);
  }));
};
