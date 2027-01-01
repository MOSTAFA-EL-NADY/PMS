// The API's response envelope and errors, shared by the shops' app and the admin app
// (src/Frontend/projects/admin), which has its own base address and so its own small client.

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

