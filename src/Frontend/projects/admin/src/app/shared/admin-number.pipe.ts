import { Pipe, PipeTransform, inject } from '@angular/core';
import { AdminLanguageService } from '../core/admin-language.service';
import { ADMIN_LOCALES } from './admin-date.pipe';

/** A count in the panel's language, with Western digits in Arabic too ("—" when missing). */
@Pipe({ name: 'adminNumber', pure: false })
export class AdminNumberPipe implements PipeTransform {
  private language = inject(AdminLanguageService);

  transform(value: number | null | undefined): string {
    if (value === null || value === undefined) return '—';
    return new Intl.NumberFormat(ADMIN_LOCALES[this.language.current()]).format(value);
  }
}
