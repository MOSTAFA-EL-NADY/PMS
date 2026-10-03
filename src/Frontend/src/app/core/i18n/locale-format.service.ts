import { Injectable, inject } from '@angular/core';
import { AuthService } from '../auth/auth.service';
import { AppLanguage } from '../models/auth.models';
import { LanguageService } from './language.service';

/**
 * Intl locale per UI language. Arabic uses Arabic month/day names and separators but
 * **Western digits** (`-u-nu-latn`): SKUs, barcodes, prices and totals must read the same on
 * every screen and receipt, and cashiers type them on a Latin keypad.
 */
const INTL_LOCALES: Record<AppLanguage, string> = {
  en: 'en-US',
  ar: 'ar-EG-u-nu-latn',
};

export type DateStyle = 'date' | 'dateTime';

// Explicit fields rather than `dateStyle: 'medium'`: in ar-EG that style is all-numeric
// (03/10/2026), which reads ambiguously as day/month vs month/day. A month name never does.
const DATE_OPTIONS: Record<DateStyle, Intl.DateTimeFormatOptions> = {
  date: { day: 'numeric', month: 'short', year: 'numeric' },
  dateTime: { day: 'numeric', month: 'short', year: 'numeric', hour: 'numeric', minute: '2-digit' },
};

/**
 * Formats dates, numbers and money in the active UI language and the tenant's currency.
 * Formatters are cached per (locale, options) — Intl constructors are expensive and the pipes
 * that call this run on every change detection.
 */
@Injectable({ providedIn: 'root' })
export class LocaleFormatService {
  private language = inject(LanguageService);
  private auth = inject(AuthService);
  private cache = new Map<string, Intl.DateTimeFormat | Intl.NumberFormat>();

  get locale(): string {
    return INTL_LOCALES[this.language.current()];
  }

  /** The tenant's currency (single currency per tenant). Older cached sessions fall back to USD. */
  get currency(): string {
    return this.auth.user()?.currencyCode || 'USD';
  }

  date(value: string | number | Date | null | undefined, style: DateStyle = 'date'): string {
    if (value === null || value === undefined || value === '') return '';
    const date = value instanceof Date ? value : new Date(value);
    if (isNaN(date.getTime())) return '';
    return this.dateFormatter(style).format(date);
  }

  number(value: number | null | undefined, fractionDigits?: number): string {
    if (value === null || value === undefined || isNaN(value)) return '';
    const options: Intl.NumberFormatOptions = fractionDigits === undefined
      ? {}
      : { minimumFractionDigits: fractionDigits, maximumFractionDigits: fractionDigits };
    return this.numberFormatter(options).format(value);
  }

  money(value: number | null | undefined, currency = this.currency): string {
    if (value === null || value === undefined || isNaN(value)) return '';
    return this.numberFormatter({ style: 'currency', currency }).format(value);
  }

  private dateFormatter(style: DateStyle): Intl.DateTimeFormat {
    const key = `d|${this.locale}|${style}`;
    let formatter = this.cache.get(key) as Intl.DateTimeFormat | undefined;
    if (!formatter) {
      formatter = new Intl.DateTimeFormat(this.locale, DATE_OPTIONS[style]);
      this.cache.set(key, formatter);
    }
    return formatter;
  }

  private numberFormatter(options: Intl.NumberFormatOptions): Intl.NumberFormat {
    const key = `n|${this.locale}|${JSON.stringify(options)}`;
    let formatter = this.cache.get(key) as Intl.NumberFormat | undefined;
    if (!formatter) {
      formatter = new Intl.NumberFormat(this.locale, options);
      this.cache.set(key, formatter);
    }
    return formatter;
  }
}
