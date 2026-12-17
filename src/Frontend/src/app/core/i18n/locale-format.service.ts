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

export type DateStyle = 'date' | 'dateTime' | 'time' | 'dayMonth';

// Explicit fields rather than `dateStyle: 'medium'`: in ar-EG that style is all-numeric
// (03/10/2026), which reads ambiguously as day/month vs month/day. A month name never does.
const DATE_OPTIONS: Record<DateStyle, Intl.DateTimeFormatOptions> = {
  date: { day: 'numeric', month: 'short', year: 'numeric' },
  dateTime: { day: 'numeric', month: 'short', year: 'numeric', hour: 'numeric', minute: '2-digit' },
  time: { hour: 'numeric', minute: '2-digit' },
  /** Chart axis labels ("21 Nov"). */
  dayMonth: { day: 'numeric', month: 'short' },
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

  /** Short form for chart axes: 1,500 → "1.5K" (ar: "1.5 ألف"). */
  compactNumber(value: number): string {
    return this.numberFormatter({ notation: 'compact', maximumFractionDigits: 1 }).format(value);
  }

  /** `value` is already a percentage (44 → "44%"). `signed` adds +/− for trends. */
  percent(value: number | null | undefined, signed = false, fractionDigits = 0): string {
    if (value === null || value === undefined || isNaN(value)) return '';
    return this.numberFormatter({
      style: 'percent',
      maximumFractionDigits: fractionDigits,
      ...(signed ? { signDisplay: 'exceptZero' as const } : {}),
    }).format(value / 100);
  }

  /** The tenant currency's symbol in the active language, for input adornments. */
  get currencySymbol(): string {
    return this.numberFormatter({ style: 'currency', currency: this.currency })
      .formatToParts(0).find(p => p.type === 'currency')?.value ?? this.currency;
  }

  /** Localized currency name, e.g. "US Dollar" / "دولار أمريكي". */
  currencyName(code: string): string {
    try {
      return new Intl.DisplayNames(this.locale, { type: 'currency' }).of(code) ?? code;
    } catch {
      return code;
    }
  }

  money(value: number | null | undefined, currency = this.currency): string {
    if (value === null || value === undefined || isNaN(value)) return '';
    return this.numberFormatter({ style: 'currency', currency }).format(value);
  }

  /**
   * A unit price or cost in the tenant currency: the currency's usual decimals, plus up to
   * `maxFractionDigits` more when the value has them (12.5 → "$12.50", 0.3333 → "$0.3333").
   */
  unitMoney(value: number | null | undefined, maxFractionDigits: number): string {
    if (value === null || value === undefined || isNaN(value)) return '';
    const base = this.numberFormatter({ style: 'currency', currency: this.currency }).resolvedOptions().minimumFractionDigits ?? 0;
    return this.numberFormatter({
      style: 'currency', currency: this.currency,
      minimumFractionDigits: base, maximumFractionDigits: Math.max(base, maxFractionDigits),
    }).format(value);
  }

  // Printed receipts are English-only (product decision), whatever the cashier's UI language.

  receiptMoney(value: number): string {
    return this.numberFormatter({ style: 'currency', currency: this.currency }, INTL_LOCALES.en).format(value);
  }

  receiptDate(value: string): string {
    return this.dateFormatter('dateTime', INTL_LOCALES.en).format(new Date(value));
  }

  private dateFormatter(style: DateStyle, locale = this.locale): Intl.DateTimeFormat {
    const key = `d|${locale}|${style}`;
    let formatter = this.cache.get(key) as Intl.DateTimeFormat | undefined;
    if (!formatter) {
      formatter = new Intl.DateTimeFormat(locale, DATE_OPTIONS[style]);
      this.cache.set(key, formatter);
    }
    return formatter;
  }

  private numberFormatter(options: Intl.NumberFormatOptions, locale = this.locale): Intl.NumberFormat {
    const key = `n|${locale}|${JSON.stringify(options)}`;
    let formatter = this.cache.get(key) as Intl.NumberFormat | undefined;
    if (!formatter) {
      formatter = new Intl.NumberFormat(locale, options);
      this.cache.set(key, formatter);
    }
    return formatter;
  }
}
