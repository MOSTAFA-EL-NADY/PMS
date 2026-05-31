import { Injectable, computed, inject, signal } from '@angular/core';
import { Observable, tap } from 'rxjs';
import { ApiService } from '../api/api.service';
import { AuthResult, AuthUser, LoginPayload, RegisterPayload } from '../models/auth.models';

const TOKEN_KEY = 'pms_token';
const USER_KEY = 'pms_user';

@Injectable({ providedIn: 'root' })
export class AuthService {
  private api = inject(ApiService);

  private _user = signal<AuthUser | null>(this.readUser());
  readonly user = this._user.asReadonly();
  readonly isAuthenticated = computed(() => !!this._user());

  login(payload: LoginPayload): Observable<AuthResult> {
    return this.api.post<AuthResult>('auth/login', payload).pipe(tap(r => this.persist(r)));
  }

  register(payload: RegisterPayload): Observable<AuthResult> {
    return this.api.post<AuthResult>('auth/register', payload).pipe(tap(r => this.persist(r)));
  }

  logout(): void {
    localStorage.removeItem(TOKEN_KEY);
    localStorage.removeItem(USER_KEY);
    this._user.set(null);
  }

  get token(): string | null {
    return localStorage.getItem(TOKEN_KEY);
  }

  private persist(result: AuthResult): void {
    localStorage.setItem(TOKEN_KEY, result.token);
    localStorage.setItem(USER_KEY, JSON.stringify(result.user));
    this._user.set(result.user);
  }

  private readUser(): AuthUser | null {
    const raw = localStorage.getItem(USER_KEY);
    if (!raw) return null;
    try { return JSON.parse(raw) as AuthUser; } catch { return null; }
  }
}
