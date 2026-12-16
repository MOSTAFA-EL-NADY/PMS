import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiService } from './api.service';
import { PagedResult } from '../models/catalog.models';
import { PosPromotion, Promotion, PromotionFilter, PromotionTotals, SavePromotionRequest } from '../models/pricing.models';
import { PAGE_SIZES } from '../config/app-constants';

@Injectable({ providedIn: 'root' })
export class PromotionsApi {
  private api = inject(ApiService);

  list(filter: PromotionFilter = {}): Observable<PagedResult<Promotion>> {
    return this.api.get<PagedResult<Promotion>>('promotions', {
      ...filter,
      page: filter.page ?? 1,
      pageSize: filter.pageSize ?? PAGE_SIZES.promotions,
    });
  }

  totals(): Observable<PromotionTotals> {
    return this.api.get<PromotionTotals>('promotions/totals');
  }

  get(id: string): Observable<Promotion> {
    return this.api.get<Promotion>(`promotions/${id}`);
  }

  create(request: SavePromotionRequest): Observable<Promotion> {
    return this.api.post<Promotion>('promotions', request);
  }

  update(id: string, request: SavePromotionRequest): Observable<Promotion> {
    return this.api.put<Promotion>(`promotions/${id}`, request);
  }

  setActive(id: string, isActive: boolean): Observable<Promotion> {
    return this.api.put<Promotion>(`promotions/${id}/active`, { isActive });
  }

  /** Every promotion the till may apply, in id order (the engine's tie-break order). */
  forPos(): Observable<PosPromotion[]> {
    return this.api.getAll<PosPromotion>('promotions/pos');
  }
}
