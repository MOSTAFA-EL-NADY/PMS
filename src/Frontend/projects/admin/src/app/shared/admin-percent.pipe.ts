import { Pipe, PipeTransform, inject } from '@angular/core';
import { AdminLanguageService } from '../core/admin-language.service';
import { ADMIN_LOCALES } from './admin-date.pipe';

/** A percent change from the API (50 = +50 %), with its sign, in the panel's language ("—" when there's nothing to compare). */
@Pipe({ name: 'adminPercent', pure: false })
export class AdminPercentPipe implements PipeTransform {
  private language = inject(AdminLanguageService);

  transform(value: number | null | undefined): string {
    if (value === null || value === undefined) return '—';
    return new Intl.NumberFormat(ADMIN_LOCALES[this.language.current()], {
      style: 'percent', maximumFractionDigits: 1, signDisplay: 'exceptZero',
    }).format(value / 100);
  }
}
