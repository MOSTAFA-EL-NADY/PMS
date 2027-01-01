import { Pipe, PipeTransform, inject } from '@angular/core';
import { AdminLanguageService } from '../core/admin-language.service';

/** Intl locale per language; Arabic with Western digits, as everywhere in PMS. */
const LOCALES = { en: 'en-GB', ar: 'ar-EG-u-nu-latn' } as const;
const FORMAT: Intl.DateTimeFormatOptions = { dateStyle: 'medium', timeStyle: 'short' };

/** A UTC instant from the API, shown in the browser's zone and the panel's language ("—" when empty). */
@Pipe({ name: 'adminDate', pure: false })
export class AdminDatePipe implements PipeTransform {
  private language = inject(AdminLanguageService);

  transform(value: string | null | undefined): string {
    if (!value) return '—';
    return new Intl.DateTimeFormat(LOCALES[this.language.current()], FORMAT).format(new Date(value));
  }
}
