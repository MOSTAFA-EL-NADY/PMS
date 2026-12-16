import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiService } from './api.service';
import { PagedResult } from '../models/catalog.models';
import {
  AdjustLoyaltyPointsRequest, Customer, CustomerFilter, CustomerTotals, LoyaltySettings, LoyaltyTransaction, SaveCustomerRequest,
} from '../models/customer.models';
import { PAGE_SIZES } from '../config/app-constants';

@Injectable({ providedIn: 'root' })
export class CustomersApi {
  private api = inject(ApiService);

  list(filter: CustomerFilter = {}): Observable<PagedResult<Customer>> {
    return this.api.get<PagedResult<Customer>>('customers', {
      ...filter,
      page: filter.page ?? 1,
      pageSize: filter.pageSize ?? PAGE_SIZES.customers,
    });
  }

  /** POS picker: active customers by name, phone or email. */
  search(search: string): Observable<PagedResult<Customer>> {
    return this.api.get<PagedResult<Customer>>('customers', {
      search: search || undefined, isActive: true, page: 1, pageSize: PAGE_SIZES.customerPicker,
    });
  }

  totals(): Observable<CustomerTotals> {
    return this.api.get<CustomerTotals>('customers/totals');
  }

  get(id: string): Observable<Customer> {
    return this.api.get<Customer>(`customers/${id}`);
  }

  create(request: SaveCustomerRequest): Observable<Customer> {
    return this.api.post<Customer>('customers', request);
  }

  update(id: string, request: SaveCustomerRequest): Observable<Customer> {
    return this.api.put<Customer>(`customers/${id}`, request);
  }

  setActive(id: string, isActive: boolean): Observable<Customer> {
    return this.api.put<Customer>(`customers/${id}/active`, { isActive });
  }

  /** Newest first. */
  ledger(id: string, page = 1): Observable<PagedResult<LoyaltyTransaction>> {
    return this.api.get<PagedResult<LoyaltyTransaction>>(`customers/${id}/loyalty`, {
      page, pageSize: PAGE_SIZES.customerLedger,
    });
  }

  adjustPoints(id: string, request: AdjustLoyaltyPointsRequest): Observable<LoyaltyTransaction> {
    return this.api.post<LoyaltyTransaction>(`customers/${id}/loyalty/adjustments`, request);
  }
}

@Injectable({ providedIn: 'root' })
export class LoyaltySettingsApi {
  private api = inject(ApiService);

  get(): Observable<LoyaltySettings> {
    return this.api.get<LoyaltySettings>('loyalty/settings');
  }

  update(settings: LoyaltySettings): Observable<LoyaltySettings> {
    return this.api.put<LoyaltySettings>('loyalty/settings', settings);
  }
}
