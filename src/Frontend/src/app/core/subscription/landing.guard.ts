import { inject } from '@angular/core';
import { CanMatchFn } from '@angular/router';
import { AuthService } from '../auth/auth.service';
import { IS_DESKTOP } from '../desktop/edition';

/**
 * `/` is the public landing page for a visitor on the web edition. A signed-in user, and every
 * desktop install (one shop, no plans), falls through to the shell, which opens their own screen.
 */
export const landingMatch: CanMatchFn = () => !IS_DESKTOP && !inject(AuthService).isAuthenticated();
