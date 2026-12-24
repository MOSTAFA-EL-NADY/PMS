import { LoadErrorComponent } from '../../../../shared/components/load-error/load-error.component';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { SettingsApi } from '../../../../core/api/organization.api';
import { AuthService } from '../../../../core/auth/auth.service';
import { FIELD_LENGTHS } from '../../../../core/config/app-constants';
import { ErrorMessageService } from '../../../../core/i18n/error-message.service';
import { LocaleFormatService } from '../../../../core/i18n/locale-format.service';
import { TimeZoneSelectComponent } from '../../../../shared/components/time-zone-select/time-zone-select.component';

/**
 * Settings → General, all real: the business's name and phone (data, any language), its currency
 * (fixed at registration, read-only) and its main time zone. Each block saves on its own.
 */
@Component({
  selector: 'app-general-settings',
  standalone: true,
  imports: [LoadErrorComponent, FormsModule, TranslocoDirective, TimeZoneSelectComponent],
  templateUrl: './general-settings.component.html',
  styleUrl: './general-settings.component.scss',
})
export class GeneralSettingsComponent implements OnInit {
  private settingsApi = inject(SettingsApi);
  private auth = inject(AuthService);
  private errors = inject(ErrorMessageService);
  private transloco = inject(TranslocoService);
  private format = inject(LocaleFormatService);

  readonly fieldLengths = FIELD_LENGTHS;
  readonly canEdit = this.auth.can('settings.manage');

  /** Nothing can be saved until the current values have loaded, so a save never blanks them. */
  loaded = signal(false);
  loadError = signal<string | null>(null);

  businessName = '';
  contactPhone = '';
  savingProfile = signal(false);
  profileSaved = signal(false);
  profileError = signal<string | null>(null);

  /**
   * The main time zone. New branches start in it, and "all branches" reports and things with no
   * branch count their days in it. Branches keep their own zones.
   */
  timeZone = signal('');
  savingZone = signal(false);
  zoneSaved = signal(false);
  zoneError = signal<string | null>(null);

  /** The tenant's single currency (fixed at registration), with its name in the UI language. */
  get currency(): string { return `${this.format.currency} — ${this.format.currencyName(this.format.currency)}`; }

  ngOnInit(): void { this.load(); }

  load(): void {
    this.loadError.set(null);
    this.settingsApi.general().subscribe({
      next: general => {
        this.businessName = general.businessName;
        this.contactPhone = general.contactPhone ?? '';
        this.timeZone.set(general.timeZone);
        this.loaded.set(true);
      },
      error: e => this.loadError.set(this.errors.message(e)),
    });
  }

  saveProfile(): void {
    this.profileSaved.set(false);
    this.profileError.set(null);
    const name = this.businessName.trim();
    if (!name) {
      this.profileError.set(this.transloco.translate('settings.general.businessNameRequired'));
      return;
    }
    this.savingProfile.set(true);
    this.settingsApi.setBusinessProfile({ businessName: name, contactPhone: this.contactPhone.trim() || null }).subscribe({
      next: general => {
        this.savingProfile.set(false);
        this.businessName = general.businessName;
        this.contactPhone = general.contactPhone ?? '';
        // The app bar, receipts and exports read the name from the session: they follow at once.
        this.auth.setTenantName(general.businessName);
        this.profileSaved.set(true);
      },
      error: e => {
        this.savingProfile.set(false);
        this.profileError.set(this.errors.message(e));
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
}
