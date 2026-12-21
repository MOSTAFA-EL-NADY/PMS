import { Injectable, inject, signal } from '@angular/core';
import { Observable, tap } from 'rxjs';
import { ApiService } from '../api/api.service';
import { AuthService } from '../auth/auth.service';

/** Settings → Receipts, as the API sends it (`ReceiptSettingsDto`). */
export interface ReceiptSettings {
  /** Extra line under the business name (data), or null. */
  headerNote: string | null;
  /** Closing message (data), or null for none. */
  footerMessage: string | null;
  showStoreAddress: boolean;
  showBusinessPhone: boolean;
  showPoints: boolean;
  /** The business's phone from Settings → General (read-only here). */
  businessPhone: string | null;
}

export type ReceiptSettingsRequest = Omit<ReceiptSettings, 'businessPhone'>;

/** What receipts print until the owner saves their own — mirrors `ReceiptSettings` defaults on the server. */
export const DEFAULT_RECEIPT_SETTINGS: ReceiptSettings = {
  headerNote: null,
  footerMessage: 'Thank you for your purchase!',
  showStoreAddress: true,
  showBusinessPhone: true,
  showPoints: true,
  businessPhone: null,
};

const STORAGE_PREFIX = 'pms.receiptSettings.';

/**
 * What printed receipts and return slips show. Read once per session and kept on the device per
 * business, so a till that is offline still prints the owner's header and footer.
 */
@Injectable({ providedIn: 'root' })
export class ReceiptSettingsService {
  private api = inject(ApiService);
  private auth = inject(AuthService);
  /** The business whose settings were last asked for (a sign-in as another business asks again). */
  private loadedFor: string | null = null;

  readonly settings = signal<ReceiptSettings>(this.cached() ?? DEFAULT_RECEIPT_SETTINGS);

  /** Loads the settings once per business; a failure (offline, no access) keeps the copy on the device. */
  ensureLoaded(): void {
    const tenantId = this.auth.user()?.tenantId ?? null;
    if (!tenantId || this.loadedFor === tenantId) return;
    this.loadedFor = tenantId;
    this.settings.set(this.cached() ?? DEFAULT_RECEIPT_SETTINGS);
    this.fetch().subscribe({ error: () => { this.loadedFor = null; } });
  }

  fetch(): Observable<ReceiptSettings> {
    return this.api.get<ReceiptSettings>('settings/receipt').pipe(tap(s => this.keep(s)));
  }

  save(request: ReceiptSettingsRequest): Observable<ReceiptSettings> {
    return this.api.put<ReceiptSettings>('settings/receipt', request).pipe(tap(s => this.keep(s)));
  }

  private keep(settings: ReceiptSettings): void {
    this.settings.set(settings);
    const key = this.key();
    if (key) localStorage.setItem(key, JSON.stringify(settings));
  }

  private cached(): ReceiptSettings | null {
    const key = this.key();
    const raw = key ? localStorage.getItem(key) : null;
    if (!raw) return null;
    try { return { ...DEFAULT_RECEIPT_SETTINGS, ...(JSON.parse(raw) as Partial<ReceiptSettings>) }; } catch { return null; }
  }

  private key(): string | null {
    const tenantId = this.auth.user()?.tenantId;
    return tenantId ? STORAGE_PREFIX + tenantId : null;
  }
}
