import { HttpClient, HttpErrorResponse, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { EMPTY, Observable, OperatorFunction, catchError, expand, from, map, mergeMap, of, reduce, switchMap, throwError, toArray } from 'rxjs';
import { environment } from '../../../environments/environment';
import { CursorPage, PagedResult } from '../models/catalog.models';
import { PAGE_FETCH_CONCURRENCY, PAGE_SIZES } from '../config/app-constants';

/**
 * One backend failure. `code` is a translation key (e.g. `PRODUCT.SKU_TAKEN`) resolved in the UI
 * with `params`; `devMessage` is English for debugging only and must not be shown to users.
 */
export interface ApiError {
  code: string;
  devMessage: string;
  field?: string;
  params?: Record<string, unknown>;
}

/** Unified API envelope returned by every backend endpoint. */
export interface ApiResponse<T> {
  success: boolean;
  data: T;
  errors?: ApiError[];
  /** On a failure: the request's correlation id, the reference that finds it in the server log. */
  traceId?: string;
}

/** Response header with the request's correlation id (the API exposes it to the browser). */
export const CORRELATION_ID_HEADER = 'X-Correlation-Id';

/** Client-side codes (no server response to carry one). Translated like server codes. */
export const CLIENT_ERROR_CODES = { network: 'COMMON.NETWORK', unexpected: 'COMMON.UNEXPECTED' } as const;

/**
 * Every failed API call surfaces as this, whether the server answered with an error envelope or
 * the request never reached it. Resolve `errors` to text with ErrorMessageService — never show `message`.
 */
export class ApiRequestError extends Error {
  /** @param traceId the request's correlation id when the server answered (quote it to find the log lines). */
  constructor(readonly errors: ApiError[], readonly status: number, readonly traceId?: string) {
    super(errors.map(e => e.devMessage).join(', ') || 'Request failed');
    this.name = 'ApiRequestError';
  }
}

/**
 * Thin wrapper over HttpClient that prepends the API base URL and unwraps ApiResponse<T>.
 * Failures are normalized to ApiRequestError carrying the server's error codes.
 */
@Injectable({ providedIn: 'root' })
export class ApiService {
  private http = inject(HttpClient);
  private base = environment.apiBaseUrl;

  get<T>(path: string, params?: Record<string, string | number | boolean | undefined>): Observable<T> {
    return this.http
      .get<ApiResponse<T>>(this.url(path), { params: this.toParams(params) })
      .pipe(this.handle<T>());
  }

  /**
   * Every item of a paged list endpoint, for pickers that need the whole set (stores, categories…).
   * Every list on the API is paged (max 200 per page), so this reads page 1, then the remaining
   * pages, at most `PAGE_FETCH_CONCURRENCY` at a time so the user's next request isn't queued
   * behind them, and concatenates them in order. Large sets use `getAllByCursor` instead.
   */
  getAll<T>(path: string, params?: Record<string, string | number | boolean | undefined>): Observable<T[]> {
    const page = (n: number) => this.get<PagedResult<T>>(path, { ...params, page: n, pageSize: PAGE_SIZES.max });
    return page(1).pipe(
      switchMap(first => first.totalPages <= 1
        ? of(first.items)
        : from(Array.from({ length: first.totalPages - 1 }, (_, i) => i + 2)).pipe(
            mergeMap(n => page(n).pipe(map(r => ({ n, items: r.items }))), PAGE_FETCH_CONCURRENCY),
            toArray(),
            map(rest => [first.items, ...rest.sort((a, b) => a.n - b.n).map(r => r.items)].flat()))),
    );
  }

  /**
   * Every row of a bulk (cursor) list endpoint: one page at a time, each asking for the rows after the
   * previous page's `next`, until there is none. A single request is in flight, so scans and saves
   * never wait behind the download; unsubscribing stops it.
   */
  getAllByCursor<T>(
    path: string, params?: Record<string, string | number | boolean | undefined>, limit: number = PAGE_SIZES.bulk): Observable<T[]> {
    return this.cursorPages<CursorPage<T>>(path, params, limit).pipe(
      reduce((all, page) => all.concat(page.items), [] as T[]));
  }

  /**
   * The pages of a bulk list one by one, for a caller that needs more than the rows (the till's
   * offline copy reads `asOf` and `removedIds`). Each page is asked for once the previous one arrived.
   */
  cursorPages<P extends { next?: string | null }>(
    path: string, params?: Record<string, string | number | boolean | undefined>, limit: number = PAGE_SIZES.bulk): Observable<P> {
    const page = (cursor?: string) => this.get<P>(path, { ...params, limit, cursor });
    return page().pipe(expand(p => p.next ? page(p.next) : EMPTY));
  }

  post<T>(path: string, body: unknown): Observable<T> {
    return this.http.post<ApiResponse<T>>(this.url(path), body).pipe(this.handle<T>());
  }

  put<T>(path: string, body: unknown): Observable<T> {
    return this.http.put<ApiResponse<T>>(this.url(path), body).pipe(this.handle<T>());
  }

  delete<T>(path: string): Observable<T> {
    return this.http.delete<ApiResponse<T>>(this.url(path)).pipe(this.handle<T>());
  }

  private url(path: string): string {
    return `${this.base}/${path.replace(/^\//, '')}`;
  }

  /** Correlation id of the last API call that failed with a server answer; browser error reports carry it. */
  lastFailedTraceId: string | undefined;

  private handle<T>(): OperatorFunction<ApiResponse<T>, T> {
    return source => source.pipe(
      catchError((error: unknown) => throwError(() => this.toApiError(error))),
      map(response => {
        if (!response?.success) {
          this.lastFailedTraceId = response?.traceId ?? this.lastFailedTraceId;
          throw new ApiRequestError(response?.errors ?? [{ code: CLIENT_ERROR_CODES.unexpected, devMessage: 'Request failed' }], 200, response?.traceId);
        }
        return response.data;
      })
    );
  }

  private toApiError(error: unknown): ApiRequestError {
    if (!(error instanceof HttpErrorResponse)) {
      return new ApiRequestError([{ code: CLIENT_ERROR_CODES.unexpected, devMessage: String(error) }], 0);
    }
    const body = error.error as Partial<ApiResponse<unknown>> | null;
    const traceId = (typeof body?.traceId === 'string' ? body.traceId : null)
      ?? error.headers?.get(CORRELATION_ID_HEADER) ?? undefined;
    if (traceId) this.lastFailedTraceId = traceId;
    if (Array.isArray(body?.errors) && body.errors.length > 0) {
      return new ApiRequestError(body.errors, error.status, traceId);
    }
    const code = error.status === 0 ? CLIENT_ERROR_CODES.network : CLIENT_ERROR_CODES.unexpected;
    return new ApiRequestError([{ code, devMessage: error.message }], error.status, traceId);
  }

  private toParams(params?: Record<string, string | number | boolean | undefined>): HttpParams {
    let httpParams = new HttpParams();
    if (params) {
      for (const [key, value] of Object.entries(params)) {
        if (value !== undefined && value !== null && value !== '') {
          httpParams = httpParams.set(key, String(value));
        }
      }
    }
    return httpParams;
  }
}
