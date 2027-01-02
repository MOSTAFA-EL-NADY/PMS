import { HttpClient, HttpErrorResponse, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, OperatorFunction, catchError, map, throwError } from 'rxjs';
import { ApiRequestError, ApiResponse, CLIENT_ERROR_CODES, CORRELATION_ID_HEADER } from '@pms/core/api/api-errors';
import { environment } from '../../environments/environment';

/**
 * The admin API's client: prepends its base address and unwraps ApiResponse<T>. Failures become
 * ApiRequestError with the server's codes (show them with ErrorMessageService, never `message`).
 */
@Injectable({ providedIn: 'root' })
export class AdminApiService {
  private http = inject(HttpClient);
  private base = environment.apiBaseUrl;

  /** GET with optional query values; empty ones (null, undefined, '') are left out. */
  get<T>(path: string, query?: Record<string, string | number | null | undefined>): Observable<T> {
    let params = new HttpParams();
    for (const [key, value] of Object.entries(query ?? {}))
      if (value !== null && value !== undefined && value !== '') params = params.set(key, String(value));
    return this.http.get<ApiResponse<T>>(`${this.base}${path}`, { params }).pipe(this.handle<T>());
  }

  post<T>(path: string, body: unknown = {}): Observable<T> {
    return this.http.post<ApiResponse<T>>(`${this.base}${path}`, body).pipe(this.handle<T>());
  }

  put<T>(path: string, body: unknown = {}): Observable<T> {
    return this.http.put<ApiResponse<T>>(`${this.base}${path}`, body).pipe(this.handle<T>());
  }

  /** True for a request to this API (the interceptor adds the admin token to these only). */
  isOwn(url: string): boolean {
    return url.startsWith(this.base);
  }

  private handle<T>(): OperatorFunction<ApiResponse<T>, T> {
    return source => source.pipe(
      catchError((error: unknown) => throwError(() => toApiError(error))),
      map(response => {
        if (!response?.success)
          throw new ApiRequestError(response?.errors ?? [{ code: CLIENT_ERROR_CODES.unexpected, devMessage: 'Request failed' }], 200, response?.traceId);
        return response.data;
      }));
  }
}

function toApiError(error: unknown): ApiRequestError {
  if (!(error instanceof HttpErrorResponse))
    return new ApiRequestError([{ code: CLIENT_ERROR_CODES.unexpected, devMessage: String(error) }], 0);
  const body = error.error as Partial<ApiResponse<unknown>> | null;
  const traceId = (typeof body?.traceId === 'string' ? body.traceId : null) ?? error.headers?.get(CORRELATION_ID_HEADER) ?? undefined;
  if (Array.isArray(body?.errors) && body.errors.length > 0) return new ApiRequestError(body.errors, error.status, traceId);
  const code = error.status === 0 ? CLIENT_ERROR_CODES.network : CLIENT_ERROR_CODES.unexpected;
  return new ApiRequestError([{ code, devMessage: error.message }], error.status, traceId);
}
