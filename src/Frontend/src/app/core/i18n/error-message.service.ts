import { Injectable, inject } from '@angular/core';
import { TranslocoService } from '@jsverse/transloco';
import { ApiError, ApiRequestError, CLIENT_ERROR_CODES } from '../api/api.service';

/**
 * Turns API failures into text in the active language. The backend sends only codes
 * (`PRODUCT.SKU_TAKEN`) with params; translations live under `errors.*` in `public/i18n/{lang}.json`,
 * and field names used by `VALIDATION.*` messages under `fields.*`.
 */
@Injectable({ providedIn: 'root' })
export class ErrorMessageService {
  private transloco = inject(TranslocoService);

  /** One line per error, translated. Accepts anything a subscription's `error` callback receives. */
  message(error: unknown): string {
    const errors = error instanceof ApiRequestError
      ? error.errors
      : [{ code: CLIENT_ERROR_CODES.unexpected, devMessage: String(error) }];

    return [...new Set(errors.map(e => this.translate(e)))].join('\n');
  }

  private translate(error: ApiError): string {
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
