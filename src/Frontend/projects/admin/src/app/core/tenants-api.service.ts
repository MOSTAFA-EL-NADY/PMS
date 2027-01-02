import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { ADMIN_PAGE_SIZE } from './admin-constants';
import { AdminApiService } from './admin-api.service';
import {
  BillingCycle, FoundUser, PagedResult, PaymentMethod, PaymentStatus, PaymentsSummary, Plan, PlatformPayment, RecordPayment, PlatformSettings, SubscriptionState, SuspendReason, TenantDetail, TenantEvent,
  TenantListItem, TenantNote, TenantState, TenantUser,
} from './tenant.models';

export interface TenantListQuery {
  search?: string;
  state?: TenantState | null;
  subscription?: SubscriptionState | null;
  sort?: string;
  page: number;
}

export interface PaymentListQuery {
  status?: PaymentStatus | null;
  tenantId?: string | null;
  method?: PaymentMethod | null;
  search?: string;
  sort?: string;
  page: number;
}

/** The shops and their users (api/tenants, api/users on the admin API). */
@Injectable({ providedIn: 'root' })
export class TenantsApiService {
  private api = inject(AdminApiService);

  list(q: TenantListQuery): Observable<PagedResult<TenantListItem>> {
    return this.api.get('/tenants', {
      search: q.search, state: q.state, subscription: q.subscription, sort: q.sort, page: q.page, pageSize: ADMIN_PAGE_SIZE,
    });
  }

  get(id: string): Observable<TenantDetail> {
    return this.api.get(`/tenants/${id}`);
  }

  suspend(id: string, reasonCode: SuspendReason, note: string): Observable<TenantDetail> {
    return this.api.post(`/tenants/${id}/suspend`, { reasonCode, note: note.trim() || null });
  }

  resume(id: string, note: string): Observable<TenantDetail> {
    return this.api.post(`/tenants/${id}/resume`, { note: note.trim() || null });
  }

  changeSubscription(id: string, planId: string, cycle: BillingCycle, note: string): Observable<TenantDetail> {
    return this.api.put(`/tenants/${id}/subscription`, { planId, cycle, note: note.trim() || null });
  }

  /** `months` more, or to the end of `until` (yyyy-MM-dd, a day in the shop's time zone). */
  extend(id: string, change: { months: number } | { until: string }, note: string): Observable<TenantDetail> {
    const body = 'months' in change ? { months: change.months, until: null } : { months: null, until: change.until };
    return this.api.post(`/tenants/${id}/extend`, { ...body, note: note.trim() || null });
  }

  startTrial(id: string, days: number, note: string): Observable<TenantDetail> {
    return this.api.post(`/tenants/${id}/trial`, { days, note: note.trim() || null });
  }

  plans(page = 1): Observable<PagedResult<Plan>> {
    return this.api.get('/plans', { page, pageSize: ADMIN_PAGE_SIZE });
  }

  updatePlan(id: string, p: Pick<Plan, 'nameAr' | 'nameEn' | 'priceMonthly' | 'priceYearly' | 'isPublic' | 'isActive'>): Observable<Plan> {
    return this.api.put(`/plans/${id}`, p);
  }

  settings(): Observable<PlatformSettings> {
    return this.api.get('/settings');
  }

  saveSettings(s: PlatformSettings): Observable<PlatformSettings> {
    return this.api.put('/settings', s);
  }

  events(id: string, page: number): Observable<PagedResult<TenantEvent>> {
    return this.api.get(`/tenants/${id}/events`, { page, pageSize: ADMIN_PAGE_SIZE });
  }

  notes(id: string, page: number): Observable<PagedResult<TenantNote>> {
    return this.api.get(`/tenants/${id}/notes`, { page, pageSize: ADMIN_PAGE_SIZE });
  }

  addNote(id: string, text: string): Observable<TenantNote> {
    return this.api.post(`/tenants/${id}/notes`, { text });
  }

  users(id: string, search: string, page: number): Observable<PagedResult<TenantUser>> {
    return this.api.get(`/tenants/${id}/users`, { search, page, pageSize: ADMIN_PAGE_SIZE });
  }

  setUserActive(id: string, userId: string, active: boolean): Observable<TenantUser> {
    return this.api.post(`/tenants/${id}/users/${userId}/${active ? 'enable' : 'disable'}`);
  }

  sendPasswordLink(id: string, userId: string): Observable<boolean> {
    return this.api.post(`/tenants/${id}/users/${userId}/send-reset`);
  }

  searchUsers(email: string, page: number): Observable<PagedResult<FoundUser>> {
    return this.api.get('/users', { email, page, pageSize: ADMIN_PAGE_SIZE });
  }

  payments(q: PaymentListQuery): Observable<PagedResult<PlatformPayment>> {
    return this.api.get('/payments', {
      status: q.status, tenantId: q.tenantId, method: q.method, search: q.search, sort: q.sort, page: q.page, pageSize: ADMIN_PAGE_SIZE,
    });
  }

  paymentsSummary(): Observable<PaymentsSummary> {
    return this.api.get('/payments/summary');
  }

  /** The money arrived: the shop's period moves on by the payment's cycle. */
  confirmPayment(id: string, note: string): Observable<PlatformPayment> {
    return this.api.post(`/payments/${id}/confirm`, { note: note.trim() || null });
  }

  /** The shop's owner sees `reason` as typed. */
  rejectPayment(id: string, reason: string): Observable<PlatformPayment> {
    return this.api.post(`/payments/${id}/reject`, { reason: reason.trim() });
  }

  /** Money the shop sent another way: confirmed at once. */
  recordPayment(p: RecordPayment): Observable<PlatformPayment> {
    return this.api.post('/payments', p);
  }
}
