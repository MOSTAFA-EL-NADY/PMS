import { Injectable, Injector, effect, inject } from '@angular/core';
import { Router } from '@angular/router';
import { TranslocoService } from '@jsverse/transloco';
import { ApiRequestError, ApiService } from '../api/api.service';
import { AuthService } from '../auth/auth.service';
import { CLIENT_LOGS } from '../config/app-constants';
import { ConnectivityService } from '../offline/connectivity.service';

/** One browser error as `POST /api/client-logs` takes it (`ClientErrorDto` on the API). */
export interface ClientErrorReport {
  message: string;
  stack?: string;
  route?: string;
  language?: string;
  userAgent?: string;
  reference?: string;
  count: number;
  occurredAt: string;
}

/**
 * Sends errors the app caught in the browser to the server log, so a problem on a till is seen
 * without opening its developer tools. Only for a signed-in user who doesn't have to change a
 * temporary password (the API takes nothing else); before that, errors stay in the console. Errors
 * are gathered for a moment and sent together; the same error on the same screen goes once a
 * minute with a count; at most `CLIENT_LOGS.maxPerMinute` a minute; while offline a few wait for
 * the server. Sending never throws and never reports its own failure.
 */
@Injectable({ providedIn: 'root' })
export class ClientLogService {
  private injector = inject(Injector);
  private queue: ClientErrorReport[] = [];
  private lastSent = new Map<string, number>();
  private sentThisMinute: number[] = [];
  private timer: ReturnType<typeof setTimeout> | null = null;
  private sending = false;

  constructor() {
    // When the server is reachable again, send what waited.
    effect(() => {
      if (this.connectivity.online() && this.queue.length > 0) this.scheduleFlush();
    });
  }

  private get connectivity(): ConnectivityService { return this.injector.get(ConnectivityService); }

  /**
   * Errors thrown outside Angular (a timer or a library's callback) never reach its ErrorHandler;
   * the window still sees them. Called once at startup (app.config).
   */
  listenToWindow(): void {
    window.addEventListener('error', event => this.report(event.error ?? event.message));
    window.addEventListener('unhandledrejection', event => this.report(event.reason));
  }

  report(error: unknown): void {
    try {
      const auth = this.injector.get(AuthService);
      if (!auth.isAuthenticated() || auth.mustChangePassword()) return;
      // Offline and session ends are expected, and the screens already say so.
      if (error instanceof ApiRequestError && (error.status === 0 || error.status === 401)) return;

      const entry = this.toReport(error);
      const key = `${entry.route}|${entry.message}`;
      const now = Date.now();
      const queued = this.queue.find(q => `${q.route}|${q.message}` === key);
      if (queued) { queued.count++; return; }
      const last = this.lastSent.get(key);
      if (last !== undefined && now - last < CLIENT_LOGS.dedupeWindowMs) return;

      if (this.queue.length >= CLIENT_LOGS.maxQueued) return;
      this.queue.push(entry);
      this.scheduleFlush();
    } catch {
      // Reporting must never break the app.
    }
  }

  private toReport(error: unknown): ClientErrorReport {
    const api = this.injector.get(ApiService);
    const router = this.injector.get(Router, null);
    const transloco = this.injector.get(TranslocoService, null);
    const err = unwrap(error);
    return {
      message: cut(err.message || String(error) || 'Unknown error', CLIENT_LOGS.maxMessageLength),
      stack: err.stack ? cut(err.stack, CLIENT_LOGS.maxStackLength) : undefined,
      // The screen only: a query string can hold a search for a name or a phone number.
      route: router ? cut(router.url.split(/[?#]/)[0], CLIENT_LOGS.maxRouteLength) : undefined,
      language: transloco?.getActiveLang(),
      userAgent: cut(navigator.userAgent, CLIENT_LOGS.maxUserAgentLength),
      reference: error instanceof ApiRequestError ? error.traceId : api.lastFailedTraceId,
      count: 1,
      occurredAt: new Date().toISOString(),
    };
  }

  private scheduleFlush(): void {
    if (this.timer) return;
    this.timer = setTimeout(() => {
      this.timer = null;
      this.flush();
    }, CLIENT_LOGS.flushDelayMs);
  }

  private flush(): void {
    if (this.sending || this.queue.length === 0 || !this.connectivity.online()) return;
    const now = Date.now();
    this.sentThisMinute = this.sentThisMinute.filter(t => now - t < CLIENT_LOGS.rateWindowMs);
    const room = Math.min(CLIENT_LOGS.maxPerBatch, CLIENT_LOGS.maxPerMinute - this.sentThisMinute.length);
    if (room <= 0) {
      this.queue = []; // over the limit: drop, a loop is already in the log
      return;
    }
    const batch = this.queue.splice(0, room);
    this.queue = [];
    batch.forEach(e => {
      this.lastSent.set(`${e.route}|${e.message}`, now);
      this.sentThisMinute.push(now);
    });

    this.sending = true;
    this.injector.get(ApiService).post<number>('client-logs', { errors: batch }).subscribe({
      next: () => { this.sending = false; },
      error: () => { this.sending = false; },
    });
  }
}

function unwrap(error: unknown): { message: string; stack?: string } {
  // Angular wraps some errors (e.g. in promises) as { rejection }.
  const inner = (error as { rejection?: unknown } | null)?.rejection ?? error;
  if (inner instanceof Error) return { message: `${inner.name}: ${inner.message}`, stack: inner.stack };
  return { message: typeof inner === 'string' ? inner : safeJson(inner) };
}

function safeJson(value: unknown): string {
  try { return JSON.stringify(value) ?? String(value); } catch { return String(value); }
}

function cut(text: string, max: number): string {
  return text.length > max ? text.slice(0, max) : text;
}
