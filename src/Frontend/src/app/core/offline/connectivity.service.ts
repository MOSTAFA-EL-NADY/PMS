import { HttpErrorResponse, HttpEventType, HttpInterceptorFn } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { tap } from 'rxjs';
import { environment } from '../../../environments/environment';
import { IS_DESKTOP } from '../desktop/edition';

/**
 * Whether the API can be reached. Two signals feed it: the browser's own online/offline events,
 * and the outcome of every API request (see `connectivityInterceptor`) — so a server that is down
 * while the network is up also counts as offline.
 *
 * Desktop edition: the API runs on the same PC, so the internet doesn't matter. Only whether the
 * API answers counts, and the cashier keeps selling online with the network cable out.
 */
@Injectable({ providedIn: 'root' })
export class ConnectivityService {
  private browserOnline = signal(navigator.onLine);
  private serverReachable = signal(true);

  /** True while API calls are expected to work. */
  readonly online = computed(() => (IS_DESKTOP || this.browserOnline()) && this.serverReachable());
  /** The browser has a network; only the server is unreachable (worth probing). Always, on the desktop. */
  readonly networkUp = computed(() => IS_DESKTOP || this.browserOnline());

  constructor() {
    window.addEventListener('online', () => {
      this.browserOnline.set(true);
      this.serverReachable.set(true); // optimistic: the next request settles it
    });
    window.addEventListener('offline', () => this.browserOnline.set(false));
  }

  reportReachable(): void {
    this.serverReachable.set(true);
  }

  reportUnreachable(): void {
    this.serverReachable.set(false);
  }
}

/** Feeds every API response (or network failure) into ConnectivityService. */
export const connectivityInterceptor: HttpInterceptorFn = (req, next) => {
  if (!req.url.startsWith(environment.apiBaseUrl)) return next(req);
  const connectivity = inject(ConnectivityService);
  return next(req).pipe(tap({
    next: event => { if (event.type === HttpEventType.Response) connectivity.reportReachable(); },
    error: (error: unknown) => {
      if (!(error instanceof HttpErrorResponse)) return;
      if (error.status === 0) connectivity.reportUnreachable();
      else connectivity.reportReachable();
    },
  }));
};
