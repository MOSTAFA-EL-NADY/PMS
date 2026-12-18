import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiService } from './api.service';
import { PagedResult } from '../models/catalog.models';
import { PAGE_SIZES } from '../config/app-constants';
import { CreateUserPayload, RoleInfo, UpdateUserPayload, UserListQuery, UserSummary } from '../models/user.models';

/** The organization's users (needs `users.manage`; a manager manages cashiers only). */
@Injectable({ providedIn: 'root' })
export class UsersApi {
  private api = inject(ApiService);

  list(query: UserListQuery): Observable<PagedResult<UserSummary>> {
    return this.api.get<PagedResult<UserSummary>>('users', { ...query, pageSize: PAGE_SIZES.users });
  }

  create(payload: CreateUserPayload): Observable<UserSummary> {
    return this.api.post<UserSummary>('users', payload);
  }

  update(id: string, payload: UpdateUserPayload): Observable<UserSummary> {
    return this.api.put<UserSummary>(`users/${id}`, payload);
  }

  setActive(id: string, isActive: boolean): Observable<UserSummary> {
    return this.api.put<UserSummary>(`users/${id}/active`, { isActive });
  }

  /** A new temporary password; the user's sessions end and they choose their own at the next sign-in. */
  resetPassword(id: string, password: string): Observable<UserSummary> {
    return this.api.post<UserSummary>(`users/${id}/reset-password`, { password });
  }

  /** The fixed roles with their permissions, most access first. */
  roles(): Observable<RoleInfo[]> {
    return this.api.getAll<RoleInfo>('roles');
  }
}
