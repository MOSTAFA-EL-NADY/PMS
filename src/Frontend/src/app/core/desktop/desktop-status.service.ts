import { Injectable, inject, signal } from '@angular/core';
import { Observable, catchError, of, tap } from 'rxjs';
import { DesktopApi } from './desktop.api';
import { DesktopStatus } from './desktop.models';
import { IS_DESKTOP } from './edition';

/**
 * The desktop edition's setup and license state, asked before sign-in (no shop data). The web
 * edition never asks: it is always set up and needs no license.
 */
@Injectable({ providedIn: 'root' })
export class DesktopStatusService {
  private api = inject(DesktopApi);
  readonly status = signal<DesktopStatus | null>(null);

  /** Fresh from the API (the setup screens change it); null when the API can't be reached. */
  load(): Observable<DesktopStatus | null> {
    if (!IS_DESKTOP) return of(null);
    return this.api.status().pipe(
      tap(status => this.status.set(status)),
      catchError(() => of(null)),
    );
  }
}
