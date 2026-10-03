import { Component, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective } from '@jsverse/transloco';
import { CategoriesComponent } from '../categories/categories.component';
import { LocaleFormatService } from '../../../core/i18n/locale-format.service';

@Component({ selector:'app-settings', standalone:true, imports:[FormsModule, CategoriesComponent, TranslocoDirective], templateUrl:'./settings.component.html', styleUrl:'./settings.component.scss' })
export class SettingsComponent {
  private format = inject(LocaleFormatService);

  /** Section codes → `settings.sections.*`. */
  activeSection = 'general';
  sections = ['general', 'stores', 'payments', 'taxes', 'categories', 'receipts', 'integrations', 'security'];

  /** Payment method codes → `settings.payments.*`. */
  readonly paymentMethods = [
    { code: 'cash', enabled: true },
    { code: 'card', enabled: true },
    { code: 'wallet', enabled: true },
    { code: 'bankTransfer', enabled: false },
  ];

  readonly currencies = ['USD', 'EUR', 'GBP', 'EGP', 'SAR', 'AED'];

  storeName = 'Downtown Store';
  taxRate    = 8;
  currency   = 'USD';
  timezone   = 'America/New_York';

  currencyName(code: string): string {
    return this.format.currencyName(code);
  }
}
