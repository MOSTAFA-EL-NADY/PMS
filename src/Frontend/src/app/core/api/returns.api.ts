import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiService } from './api.service';
import { PagedResult } from '../models/catalog.models';
import { CreateReturnRequest, ReturnFilter, ReturnSummary, ReturnTotals, SalesReturn } from '../models/return.models';
import { PAGE_SIZES } from '../config/app-constants';

@Injectable({ providedIn: 'root' })
export class ReturnsApi {
  private api = inject(ApiService);

  /** Takes items back against a sale; the server works out the refund and restocks. */
  create(request: CreateReturnRequest): Observable<SalesReturn> {
    return this.api.post<SalesReturn>('returns', request);
  }

  get(id: string): Observable<SalesReturn> {
    return this.api.get<SalesReturn>(`returns/${id}`);
  }

  /** Returns, newest first. */
  list(filter: ReturnFilter = {}): Observable<PagedResult<ReturnSummary>> {
    return this.api.get<PagedResult<ReturnSummary>>('returns', {
      ...filter,
      page: filter.page ?? 1,
      pageSize: filter.pageSize ?? PAGE_SIZES.returns,
    });
  }

  /** Count, units and refunds over the returns matching the same filters as the list. */
  totals(filter: Omit<ReturnFilter, 'page' | 'pageSize'> = {}): Observable<ReturnTotals> {
    return this.api.get<ReturnTotals>('returns/totals', { ...filter });
  }
}
