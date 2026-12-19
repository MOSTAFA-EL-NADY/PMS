import { Pipe, PipeTransform, inject } from '@angular/core';
import { DateStyle, LocaleFormatService } from '../../core/i18n/locale-format.service';
import { PRICE_SCALE } from '../../core/config/app-constants';

// These pipes are impure so they re-render when the user switches language; the service
// caches Intl formatters, so each call is a cheap lookup + format.
// Use them instead of Angular's date/number/currency pipes, whose locale is fixed at startup.

/**
 * `{{ value | appDate }}`, `{{ value | appDate:'dateTime' }}`, or with a branch's zone:
 * `{{ sale.transactionDateTime | appDate:'dateTime':zones.forStore(sale.storeId) }}`.
 * Without a zone an instant shows in the business's main zone.
 */
@Pipe({ name: 'appDate', standalone: true, pure: false })
export class AppDatePipe implements PipeTransform {
  private format = inject(LocaleFormatService);
  transform(value: string | number | Date | null | undefined, style: DateStyle = 'date', timeZone?: string | null): string {
    return this.format.date(value, style, timeZone);
  }
}

/** `{{ value | appNumber }}` or `{{ value | appNumber:2 }}` for fixed decimals. */
@Pipe({ name: 'appNumber', standalone: true, pure: false })
export class AppNumberPipe implements PipeTransform {
  private format = inject(LocaleFormatService);
  transform(value: number | null | undefined, fractionDigits?: number): string {
    return this.format.number(value, fractionDigits);
  }
}

/** `{{ cost | unitMoney }}`: a unit price/cost in the tenant's currency, keeping up to `PRICE_SCALE` decimals. */
@Pipe({ name: 'unitMoney', standalone: true, pure: false })
export class UnitMoneyPipe implements PipeTransform {
  private format = inject(LocaleFormatService);
  transform(value: number | null | undefined): string {
    return this.format.unitMoney(value, PRICE_SCALE);
  }
}

/** `{{ amount | money }}` in the tenant's currency. */
@Pipe({ name: 'money', standalone: true, pure: false })
export class MoneyPipe implements PipeTransform {
  private format = inject(LocaleFormatService);
  transform(value: number | null | undefined, currency?: string): string {
    return this.format.money(value, currency);
  }
}

/** `{{ 44 | appPercent }}` → 44%; `{{ 12 | appPercent:true }}` → +12% (trends). */
@Pipe({ name: 'appPercent', standalone: true, pure: false })
export class AppPercentPipe implements PipeTransform {
  private format = inject(LocaleFormatService);
  transform(value: number | null | undefined, signed = false, fractionDigits = 0): string {
    return this.format.percent(value, signed, fractionDigits);
  }
}

/** Every locale-aware pipe, for a component's `imports`. */
export const LOCALE_PIPES = [AppDatePipe, AppNumberPipe, MoneyPipe, UnitMoneyPipe, AppPercentPipe] as const;
