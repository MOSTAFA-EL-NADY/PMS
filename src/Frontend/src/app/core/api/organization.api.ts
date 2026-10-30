import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiService } from './api.service';
import { SaveStoreRequest, Store } from '../models/inventory.models';

@Injectable({ providedIn: 'root' })
export class StoresApi {
  private api = inject(ApiService);

  /** Active stores only unless includeInactive is set — pickers should never offer a closed store. */
  list(includeInactive = false): Observable<Store[]> {
    return this.api.getAll<Store>('store', { includeInactive });
  }

  create(request: SaveStoreRequest): Observable<string> {
    return this.api.post<string>('store', request);
  }

  update(id: string, request: SaveStoreRequest): Observable<boolean> {
    return this.api.put<boolean>(`store/${id}`, request);
  }
}
