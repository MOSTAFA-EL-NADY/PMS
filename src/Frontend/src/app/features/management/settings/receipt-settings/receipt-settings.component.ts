import { LoadErrorComponent } from '../../../../shared/components/load-error/load-error.component';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective } from '@jsverse/transloco';
import { StoresApi } from '../../../../core/api/organization.api';
import { AuthService } from '../../../../core/auth/auth.service';
import { FIELD_LENGTHS } from '../../../../core/config/app-constants';
import { ErrorMessageService } from '../../../../core/i18n/error-message.service';
import { LocaleFormatService } from '../../../../core/i18n/locale-format.service';
import { DEFAULT_RECEIPT_SETTINGS, ReceiptSettings, ReceiptSettingsService } from '../../../../core/settings/receipt-settings.service';

/**
 * Settings → Receipts: an extra line under the business name, the closing message, and whether
 * the branch address, the business phone and the customer's points print. Applies to sale
 * receipts and return slips. Beside the form, a preview of the printed slip as it will come out:
 * English labels (printed receipts are English-only), the notes exactly as typed.
 */
@Component({
  selector: 'app-receipt-settings',
  standalone: true,
  imports: [LoadErrorComponent, FormsModule, TranslocoDirective],
  templateUrl: './receipt-settings.component.html',
  styleUrl: './receipt-settings.component.scss',
})
export class ReceiptSettingsComponent implements OnInit {
  private service = inject(ReceiptSettingsService);
  private storesApi = inject(StoresApi);
  private auth = inject(AuthService);
  private errors = inject(ErrorMessageService);
  readonly format = inject(LocaleFormatService);

  readonly fieldLengths = FIELD_LENGTHS;

  /** The form, kept as signals so the preview follows every keystroke. */
  headerNote = signal('');
  footerMessage = signal('');
  showStoreAddress = signal(true);
  showBusinessPhone = signal(true);
  showPoints = signal(true);
  businessPhone = signal<string | null>(null);

  loaded = signal(false);
  loadError = signal<string | null>(null);
  saving = signal(false);
  saved = signal(false);
  error = signal<string | null>(null);

  /** The first branch, so the preview shows a real name and address. */
  private sampleStore = signal<{ name: string; address: string | null }>({ name: '', address: null });

  readonly preview = computed(() => ({
    business: this.auth.user()?.tenantName ?? '',
    headerNote: this.headerNote().trim(),
    store: this.sampleStore().name,
    address: this.showStoreAddress() ? this.sampleStore().address : null,
    phone: this.showBusinessPhone() ? this.businessPhone() : null,
    showPoints: this.showPoints(),
    footer: this.footerMessage().trim(),
  }));

  /** Sample money on the preview, in the business's currency. */
  readonly sample = { price: 120, total: 120 };

  ngOnInit(): void { this.load(); }

  load(): void {
    this.loadError.set(null);
    this.service.fetch().subscribe({
      next: s => { this.apply(s); this.loaded.set(true); },
      error: e => this.loadError.set(this.errors.message(e)),
    });
    this.storesApi.list().subscribe({
      next: stores => {
        const first = stores.find(s => !s.isWarehouse) ?? stores[0];
        if (first) this.sampleStore.set({ name: first.name, address: first.address ?? null });
      },
      error: () => undefined,
    });
  }

  save(): void {
    this.saved.set(false);
    this.error.set(null);
    this.saving.set(true);
    this.service.save({
      headerNote: this.headerNote().trim() || null,
      footerMessage: this.footerMessage().trim() || null,
      showStoreAddress: this.showStoreAddress(),
      showBusinessPhone: this.showBusinessPhone(),
      showPoints: this.showPoints(),
    }).subscribe({
      next: s => { this.saving.set(false); this.apply(s); this.saved.set(true); },
      error: e => { this.saving.set(false); this.error.set(this.errors.message(e)); },
    });
  }

  /** Puts the default closing line back in the field. */
  useDefaultFooter(): void {
    this.footerMessage.set(DEFAULT_RECEIPT_SETTINGS.footerMessage ?? '');
  }

  private apply(s: ReceiptSettings): void {
    this.headerNote.set(s.headerNote ?? '');
    this.footerMessage.set(s.footerMessage ?? '');
    this.showStoreAddress.set(s.showStoreAddress);
    this.showBusinessPhone.set(s.showBusinessPhone);
    this.showPoints.set(s.showPoints);
    this.businessPhone.set(s.businessPhone);
  }
}
