import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { map } from 'rxjs';
import { DesktopStatusService } from './desktop-status.service';
import { IS_DESKTOP } from './edition';

/** Screens that exist only in the desktop edition (setup, recovery key): the web goes to sign-in. */
export const desktopOnlyGuard: CanActivateFn = () => IS_DESKTOP || inject(Router).createUrlTree(['/login']);

/**
 * Desktop edition: setup runs once per PC. `needsSetup` true guards the setup screens (once the PC
 * has its shop they send to sign-in); false guards sign-in (before setup it sends to setup). The web
 * edition passes through. If the API can't be reached the screen opens and shows the error itself.
 */
export const desktopSetupGuard = (needsSetup: boolean): CanActivateFn => () => {
  if (!IS_DESKTOP) return true;
  const router = inject(Router);
  return inject(DesktopStatusService).load().pipe(map(status =>
    !status || status.setupRequired === needsSetup ? true : router.createUrlTree([needsSetup ? '/login' : '/setup'])));
};
