import { Injectable, inject } from '@angular/core';
import { TranslocoService } from '@jsverse/transloco';
import { ApiError, ApiRequestError, CLIENT_ERROR_CODES } from '../api/api.service';
import { isolate } from '../../shared/utils/bidi';

/** `errors.COMMON.UNEXPECTED` with the request's reference, when the server sent one. */
const UNEXPECTED_WITH_REFERENCE = 'COMMON.UNEXPECTED_WITH_REFERENCE';

/**
 * Turns API failures into text in the active language. The backend sends only codes
 * (`PRODUCT.SKU_TAKEN`) with params; translations live under `errors.*` in `public/i18n/{lang}.json`,
 * and field names used by `VALIDATION.*` messages under `fields.*`.
 */
@Injectable({ providedIn: 'root' })
export class ErrorMessageService {
  private transloco = inject(TranslocoService);

  /**
   * One line per error, translated. Accepts anything a subscription's `error` callback receives.
   * An unexpected server error names its reference (the request's correlation id), which finds the
   * problem in the server log when the user passes it on.
   */
  message(error: unknown): string {
    const errors = error instanceof ApiRequestError
      ? error.errors
      : [{ code: CLIENT_ERROR_CODES.unexpected, devMessage: String(error) }];
    const reference = error instanceof ApiRequestError ? error.traceId : undefined;

    return [...new Set(errors.map(e => this.translate(e, reference)))].join('\n');
  }

  private translate(error: ApiError, reference?: string): string {
    if (error.code === CLIENT_ERROR_CODES.unexpected && reference) {
      return this.transloco.translate(`errors.${UNEXPECTED_WITH_REFERENCE}`, { reference: isolate(reference) });
    }
    const key = `errors.${error.code}`;
    const params = { ...error.params, field: this.fieldLabel(error.field) };
    const text = this.transloco.translate(key, params);

    if (text === key) {
      console.warn(`[i18n] No translation for error code "${error.code}" — ${error.devMessage}`);
      return this.transloco.translate(`errors.${CLIENT_ERROR_CODES.unexpected}`);
    }
    return text;
  }

  /** "variants[2].sku" → translated "SKU"; unknown fields fall back to a generic "This field". */
  private fieldLabel(field?: string): string {
    const name = field?.split('.').pop()?.replace(/\[\d+\]$/, '');
    if (!name) return this.transloco.translate('fields._default');
    const key = `fields.${name}`;
    const label = this.transloco.translate(key);
    return label === key ? this.transloco.translate('fields._default') : label;
  }
}
