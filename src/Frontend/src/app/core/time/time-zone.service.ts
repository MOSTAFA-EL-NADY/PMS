import { Injectable, computed, inject, signal } from '@angular/core';
import { AuthService } from '../auth/auth.service';
import { DEFAULT_TIME_ZONE } from '../config/app-constants';

const STORE_ZONES_KEY = 'pms_store_zones';

/**
 * The time zones that decide a calendar day in the UI, matching what the API decides on its side
 * (`IBusinessTimeZones`): a branch's own zone, or the business's main zone when no branch is
 * meant ("all branches", things with no branch). Report periods are built in that zone, and
 * dates are shown in it — never in the zone of the computer the browser runs on.
 *
 * Branch zones come with every store list the app loads (`StoresApi.list`) and are kept on the
 * device, so an offline till still prints its receipts in its branch's time.
 */
@Injectable({ providedIn: 'root' })
export class TimeZoneService {
  private auth = inject(AuthService);
  private storeZones = signal<Record<string, string>>(this.read());

  /** The business's main zone (Settings → General). */
  readonly main = computed(() => this.auth.user()?.timeZone || DEFAULT_TIME_ZONE);

  /** A branch's zone; the main zone for no branch or one this device hasn't seen yet. */
  forStore(storeId?: string | null): string {
    return (storeId && this.storeZones()[storeId]) || this.main();
  }

  /** Keeps the zones of a freshly loaded store list. */
  remember(stores: { id: string; timeZone?: string }[]): void {
    const next = { ...this.storeZones() };
    let changed = false;
    for (const s of stores) {
      if (s.timeZone && next[s.id] !== s.timeZone) { next[s.id] = s.timeZone; changed = true; }
    }
    if (!changed) return;
    this.storeZones.set(next);
    try { localStorage.setItem(STORE_ZONES_KEY, JSON.stringify(next)); } catch { /* storage full or blocked: memory still works */ }
  }

  /** Every IANA zone this browser knows, for the pickers (UTC included). */
  allZones(): string[] {
    const zones = typeof Intl.supportedValuesOf === 'function' ? Intl.supportedValuesOf('timeZone') : [];
    return Array.from(new Set(['UTC', ...zones]));
  }

  private read(): Record<string, string> {
    try { return JSON.parse(localStorage.getItem(STORE_ZONES_KEY) ?? '{}') as Record<string, string>; } catch { return {}; }
  }
}
