import { Pipe, PipeTransform, inject } from '@angular/core';
import { AdminLanguageService } from '../core/admin-language.service';
import { ADMIN_LOCALES } from './admin-date.pipe';

/** An amount in its currency, in the panel's language with Western digits ("—" when missing). */
@Pipe({ name: 'adminMoney', pure: false })
export class AdminMoneyPipe implements PipeTransform {
  private language = inject(AdminLanguageService);

  transform(value: number | null | undefined, currency: string): string {
    if (value === null || value === undefined) return '—';
    return new Intl.NumberFormat(ADMIN_LOCALES[this.language.current()], { style: 'currency', currency }).format(value);
  }
}
