import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { CategoriesComponent } from '../categories/categories.component';
import { LoyaltySettingsComponent } from './loyalty-settings/loyalty-settings.component';
import { DiscountSettingsComponent } from './discount-settings/discount-settings.component';
import { LocaleFormatService } from '../../../core/i18n/locale-format.service';
import { ErrorMessageService } from '../../../core/i18n/error-message.service';
import { TaxRateApi } from '../../../core/api/pos.api';
import { FIELD_LENGTHS } from '../../../core/config/app-constants';
import { SettingsApi } from '../../../core/api/organization.api';
import { AuthService } from '../../../core/auth/auth.service';
import { TimeZoneSelectComponent } from '../../../shared/components/time-zone-select/time-zone-select.component';

@Component({ selector:'app-settings', standalone:true, imports:[FormsModule, RouterLink, CategoriesComponent, LoyaltySettingsComponent, DiscountSettingsComponent, TranslocoDirective, TimeZoneSelectComponent], templateUrl:'./settings.component.html', styleUrl:'./settings.component.scss' })
export class SettingsComponent implements OnInit {
  private format = inject(LocaleFormatService);
  private taxRateApi = inject(TaxRateApi);
  private errors = inject(ErrorMessageService);
  private transloco = inject(TranslocoService);
  private settingsApi = inject(SettingsApi);
  private auth = inject(AuthService);

  /** Section codes → `settings.sections.*`. */
  activeSection = 'general';
  sections = ['general', 'stores', 'payments', 'taxes', 'discounts', 'loyalty', 'categories', 'receipts', 'integrations', 'security'];
  /** Sections with real content; every other one shows the "coming soon" placeholder. */
  readonly builtSections = ['general', 'stores', 'taxes', 'discounts', 'loyalty', 'categories'];

  readonly fieldLengths = FIELD_LENGTHS;

  /** The tenant's default tax rate — real API; applied to every sale (prices are tax-exclusive). */
  taxName    = '';
  taxRate: number | null = null;
  /** Save stays disabled until the current rate has loaded. */
  taxLoaded  = signal(false);
  savingTax  = signal(false);
  taxSaved   = signal(false);
  taxError   = signal<string | null>(null);

  /** The tenant's currency (fixed at registration), shown read-only under General. */
  get currency(): string { return this.format.currency; }

  /**
   * The business's main time zone — real API. New branches start in it, and "all branches"
   * reports and things with no branch count their days in it. Branches keep their own zones.
   */
  timeZone = signal('');
  readonly canEditTimeZone = this.auth.can('settings.manage');
  zoneLoaded = signal(false);
  savingZone = signal(false);
  zoneSaved = signal(false);
  zoneError = signal<string | null>(null);

  ngOnInit(): void {
    this.settingsApi.general().subscribe({
      next: general => { this.timeZone.set(general.timeZone); this.zoneLoaded.set(true); },
      error: e => this.zoneError.set(this.errors.message(e)),
    });
    this.taxRateApi.getDefault().subscribe({
      next: rate => {
        this.taxName = rate?.name ?? '';
        this.taxRate = rate?.ratePercent ?? 0;
        this.taxLoaded.set(true);
      },
      error: e => this.taxError.set(this.errors.message(e)),
    });
  }

  saveTaxRate(): void {
    this.taxSaved.set(false);
    this.taxError.set(null);
    // An empty field is not "0%": ask for a number instead of silently removing the tax.
    const rate = this.taxRate as number | string | null | undefined;
    if (rate === null || rate === undefined || rate === '' || Number.isNaN(Number(rate))) {
      this.taxError.set(this.transloco.translate('settings.taxes.rateRequired'));
      return;
    }
    this.savingTax.set(true);
    this.taxRateApi.setDefault({ name: this.taxName.trim(), ratePercent: Number(rate) }).subscribe({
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

  saveTimeZone(): void {
    this.zoneSaved.set(false);
    this.zoneError.set(null);
    this.savingZone.set(true);
    this.settingsApi.setTimeZone(this.timeZone()).subscribe({
      next: general => {
        this.savingZone.set(false);
        this.timeZone.set(general.timeZone);
        // Dates and "all branches" periods follow the new zone straight away.
        this.auth.setMainTimeZone(general.timeZone);
        this.zoneSaved.set(true);
      },
      error: e => {
        this.savingZone.set(false);
        this.zoneError.set(this.errors.message(e));
      },
    });
  }

  currencyName(code: string): string {
    return this.format.currencyName(code);
  }
}
