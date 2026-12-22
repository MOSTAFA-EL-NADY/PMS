import { Injectable, inject } from '@angular/core';
import { Observable, tap } from 'rxjs';
import { ApiService } from './api.service';
import { SaveStoreRequest, Store, StoreTotals } from '../models/inventory.models';
import { TimeZoneService } from '../time/time-zone.service';

@Injectable({ providedIn: 'root' })
export class StoresApi {
  private api = inject(ApiService);
  private zones = inject(TimeZoneService);

  /** Active stores only unless includeInactive is set — pickers should never offer a closed store. */
  list(includeInactive = false): Observable<Store[]> {
    return this.api.getAll<Store>('store', { includeInactive }).pipe(tap(stores => this.zones.remember(stores)));
  }

  /** The stores screen's cards: counted by the server, never from the rows the screen holds. */
  totals(): Observable<StoreTotals> {
    return this.api.get<StoreTotals>('store/totals');
  }

  create(request: SaveStoreRequest): Observable<string> {
    return this.api.post<string>('store', request);
  }

  update(id: string, request: SaveStoreRequest): Observable<boolean> {
    return this.api.put<boolean>(`store/${id}`, request);
  }
}

/** Settings → General: currency (read-only) and the business's main time zone. */
export interface GeneralSettings {
  /** The business's name (data, any language). */
  businessName: string;
  contactPhone: string | null;
  currencyCode: string;
  timeZone: string;
}

@Injectable({ providedIn: 'root' })
export class SettingsApi {
  private api = inject(ApiService);

  general(): Observable<GeneralSettings> {
    return this.api.get<GeneralSettings>('settings/general');
  }

  /** Renames the business and sets its phone (`null` clears it). */
  setBusinessProfile(profile: { businessName: string; contactPhone: string | null }): Observable<GeneralSettings> {
    return this.api.put<GeneralSettings>('settings/general/business', profile);
  }

  setTimeZone(timeZone: string): Observable<GeneralSettings> {
    return this.api.put<GeneralSettings>('settings/general/time-zone', { timeZone });
  }
}
