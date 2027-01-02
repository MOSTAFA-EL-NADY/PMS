import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { ADMIN_PAGE_SIZE } from './admin-constants';
import { AdminApiService } from './admin-api.service';
import {
  FoundUser, PagedResult, SuspendReason, TenantDetail, TenantEvent, TenantListItem, TenantNote, TenantState, TenantUser,
} from './tenant.models';

export interface TenantListQuery {
  search?: string;
  state?: TenantState | null;
  sort?: string;
  page: number;
}

/** The shops and their users (api/tenants, api/users on the admin API). */
@Injectable({ providedIn: 'root' })
export class TenantsApiService {
  private api = inject(AdminApiService);

  list(q: TenantListQuery): Observable<PagedResult<TenantListItem>> {
    return this.api.get('/tenants', { search: q.search, state: q.state, sort: q.sort, page: q.page, pageSize: ADMIN_PAGE_SIZE });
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
}
