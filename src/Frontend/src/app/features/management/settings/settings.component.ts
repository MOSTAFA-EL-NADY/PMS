import { LoadErrorComponent } from '../../../shared/components/load-error/load-error.component';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { SubscriptionSummaryComponent } from '../../../shared/components/subscription/subscription-summary.component';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { CategoriesComponent } from '../categories/categories.component';
import { LoyaltySettingsComponent } from './loyalty-settings/loyalty-settings.component';
import { DiscountSettingsComponent } from './discount-settings/discount-settings.component';
import { GeneralSettingsComponent } from './general-settings/general-settings.component';
import { PaymentSettingsComponent } from './payment-settings/payment-settings.component';
import { ReceiptSettingsComponent } from './receipt-settings/receipt-settings.component';
import { ErrorMessageService } from '../../../core/i18n/error-message.service';
import { TaxRateApi } from '../../../core/api/pos.api';
import { FIELD_LENGTHS } from '../../../core/config/app-constants';
import { AuthService } from '../../../core/auth/auth.service';
import { IS_DESKTOP } from '../../../core/desktop/edition';
import { BackupSettingsComponent } from './desktop/backup-settings.component';
import { LicenseSettingsComponent } from './desktop/license-settings.component';
import { PrinterSettingsComponent } from './desktop/printer-settings.component';
import { SupportSettingsComponent } from './desktop/support-settings.component';

@Component({ selector:'app-settings', standalone:true, imports:[LoadErrorComponent, FormsModule, RouterLink, CategoriesComponent, LoyaltySettingsComponent, DiscountSettingsComponent, GeneralSettingsComponent, PaymentSettingsComponent, ReceiptSettingsComponent, BackupSettingsComponent, LicenseSettingsComponent, PrinterSettingsComponent, SupportSettingsComponent, SubscriptionSummaryComponent, TranslocoDirective], templateUrl:'./settings.component.html', styleUrl:'./settings.component.scss' })
export class SettingsComponent implements OnInit {
  private taxRateApi = inject(TaxRateApi);
  private errors = inject(ErrorMessageService);
  private transloco = inject(TranslocoService);
  private auth = inject(AuthService);

  /** Section codes → `settings.sections.*`. */
  activeSection = 'general';
  sections = ['general', 'stores', 'payments', 'taxes', 'discounts', 'loyalty', 'categories', 'receipts', 'security',
    // Web edition: the shop's plan, its dates and how to pay (the desktop's license is a signed file).
    ...(IS_DESKTOP ? [] : ['subscription']),
    // Desktop edition: printers are this PC's; backups, license and logs are the owner's (system.manage).
    ...(IS_DESKTOP ? ['printers'] : []),
    ...(IS_DESKTOP && this.auth.can('system.manage') ? ['backups', 'license', 'support'] : [])];

  readonly fieldLengths = FIELD_LENGTHS;
  /** Security links to the Users screen only for those who may open it. */
  readonly canManageUsers = this.auth.can('users.manage');

  /** The tenant's default tax rate — real API; applied to every sale (prices are tax-exclusive). */
  taxName    = '';
  taxRate: number | null = null;
  /** Save stays disabled until the current rate has loaded. */
  taxLoaded  = signal(false);
  savingTax  = signal(false);
  taxSaved   = signal(false);
  taxError   = signal<string | null>(null);

  private route = inject(ActivatedRoute);

  ngOnInit(): void {
    // A link can open a section (the subscription banner's "Renew").
    const section = this.route.snapshot.queryParamMap.get('section');
    if (section && this.sections.includes(section)) this.activeSection = section;
    this.loadTaxRate();
  }

  loadTaxRate(): void {
    this.taxError.set(null);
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
}
