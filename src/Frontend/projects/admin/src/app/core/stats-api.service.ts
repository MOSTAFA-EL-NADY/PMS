import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { TOP_TENANTS_PAGE_SIZE } from './admin-constants';
import { AdminApiService } from './admin-api.service';
import { OverviewStats, SignupTrend, TenantStats, TopTenant } from './stats.models';
import { PagedResult } from './tenant.models';

/** The platform's statistics (api/stats, api/tenants/{id}/stats). Every figure is worked out on the server. */
@Injectable({ providedIn: 'root' })
export class StatsApiService {
  private api = inject(AdminApiService);

  overview(): Observable<OverviewStats> {
    return this.api.get('/stats/overview');
  }

  signups(days: number): Observable<SignupTrend> {
    return this.api.get('/stats/signups', { days });
  }

  topTenants(days: number, page: number): Observable<PagedResult<TopTenant>> {
    return this.api.get('/stats/top-tenants', { days, page, pageSize: TOP_TENANTS_PAGE_SIZE });
  }

  tenant(id: string, days: number): Observable<TenantStats> {
    return this.api.get(`/tenants/${id}/stats`, { days });
  }
}
