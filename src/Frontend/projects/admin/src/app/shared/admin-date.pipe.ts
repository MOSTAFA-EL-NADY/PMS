import { Pipe, PipeTransform, inject } from '@angular/core';
import { AdminLanguageService } from '../core/admin-language.service';

/** Intl locale per language; Arabic with Western digits, as everywhere in PMS. */
export const ADMIN_LOCALES = { en: 'en-GB', ar: 'ar-EG-u-nu-latn' } as const;
const FORMATS: Record<'dateTime' | 'date', Intl.DateTimeFormatOptions> = {
  dateTime: { dateStyle: 'medium', timeStyle: 'short' },
  date: { dateStyle: 'medium' },
};

/**
 * A UTC instant from the API, shown in the browser's zone and the panel's language ("—" when empty).
 * The admin works across shops in many zones, so the admin's own clock is the one that makes sense.
 */
@Pipe({ name: 'adminDate', pure: false })
export class AdminDatePipe implements PipeTransform {
  private language = inject(AdminLanguageService);

  transform(value: string | null | undefined, format: 'dateTime' | 'date' = 'dateTime'): string {
    if (!value) return '—';
    return new Intl.DateTimeFormat(ADMIN_LOCALES[this.language.current()], FORMATS[format]).format(new Date(value));
  }
}
