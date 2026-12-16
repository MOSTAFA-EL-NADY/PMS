import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective } from '@jsverse/transloco';
import { CategoriesComponent } from '../categories/categories.component';
import { LoyaltySettingsComponent } from './loyalty-settings/loyalty-settings.component';
import { LocaleFormatService } from '../../../core/i18n/locale-format.service';
import { ErrorMessageService } from '../../../core/i18n/error-message.service';
import { TaxRateApi } from '../../../core/api/pos.api';
import { FIELD_LENGTHS } from '../../../core/config/app-constants';

@Component({ selector:'app-settings', standalone:true, imports:[FormsModule, CategoriesComponent, LoyaltySettingsComponent, TranslocoDirective], templateUrl:'./settings.component.html', styleUrl:'./settings.component.scss' })
export class SettingsComponent implements OnInit {
  private format = inject(LocaleFormatService);
  private taxRateApi = inject(TaxRateApi);
  private errors = inject(ErrorMessageService);

  /** Section codes → `settings.sections.*`. */
  activeSection = 'general';
  sections = ['general', 'stores', 'payments', 'taxes', 'loyalty', 'categories', 'receipts', 'integrations', 'security'];

  /** Payment method codes → `settings.payments.*`. */
  readonly paymentMethods = [
    { code: 'cash', enabled: true },
    { code: 'card', enabled: true },
    { code: 'wallet', enabled: true },
    { code: 'bankTransfer', enabled: false },
  ];

  readonly currencies = ['USD', 'EUR', 'GBP', 'EGP', 'SAR', 'AED'];
  readonly fieldLengths = FIELD_LENGTHS;

  storeName = 'Downtown Store';
  /** The tenant's default tax rate — real API; applied to every sale (prices are tax-exclusive). */
  taxName    = '';
  taxRate: number | null = null;
  savingTax  = signal(false);
  taxSaved   = signal(false);
  taxError   = signal<string | null>(null);
  currency   = 'USD';
  timezone   = 'America/New_York';

  ngOnInit(): void {
    this.taxRateApi.getDefault().subscribe({
      next: rate => {
        this.taxName = rate?.name ?? '';
        this.taxRate = rate?.ratePercent ?? 0;
      },
      error: e => this.taxError.set(this.errors.message(e)),
    });
  }

  saveTaxRate(): void {
    this.savingTax.set(true);
    this.taxSaved.set(false);
    this.taxError.set(null);
    this.taxRateApi.setDefault({ name: this.taxName.trim(), ratePercent: Number(this.taxRate) || 0 }).subscribe({
      next: rate => {
        this.savingTax.set(false);
        this.taxName = rate.name;
        this.taxRate = rate.ratePercent;
        this.taxSaved.set(true);
      },
      error: e => {
        this.savingTax.set(false);
        this.taxError.set(this.errors.message(e));
      },
    });
  }

  currencyName(code: string): string {
    return this.format.currencyName(code);
  }
}
