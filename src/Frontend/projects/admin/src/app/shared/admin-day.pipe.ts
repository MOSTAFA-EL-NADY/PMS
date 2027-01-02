import { Pipe, PipeTransform, inject } from '@angular/core';
import { AdminLanguageService } from '../core/admin-language.service';
import { ADMIN_LOCALES } from './admin-date.pipe';

const FORMATS: Record<'day' | 'short', Intl.DateTimeFormatOptions> = {
  day: { dateStyle: 'medium', timeZone: 'UTC' },
  short: { day: 'numeric', month: 'short', timeZone: 'UTC' },
};

/**
 * A calendar day from the API (yyyy-MM-dd, already in the right zone), shown as that same day.
 * It is read as midnight UTC and shown in UTC, so no zone can move it to the day before.
 */
@Pipe({ name: 'adminDay', pure: false })
export class AdminDayPipe implements PipeTransform {
  private language = inject(AdminLanguageService);

  transform(value: string | null | undefined, format: 'day' | 'short' = 'day'): string {
    if (!value) return '—';
    return new Intl.DateTimeFormat(ADMIN_LOCALES[this.language.current()], FORMATS[format]).format(new Date(`${value}T00:00:00Z`));
  }
}
