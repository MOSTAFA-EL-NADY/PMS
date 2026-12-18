import { Injectable, computed, inject, signal } from '@angular/core';
import { Observable, tap } from 'rxjs';
import { ApiService } from '../api/api.service';
import { MediaService } from '../media/media.service';
import { AppLanguage, AuthResult, AuthUser, ChangePasswordPayload, LoginPayload, RegisterPayload } from '../models/auth.models';

const TOKEN_KEY = 'pms_token';
const USER_KEY = 'pms_user';

@Injectable({ providedIn: 'root' })
export class AuthService {
  private api = inject(ApiService);
  private media = inject(MediaService);

  private _user = signal<AuthUser | null>(this.readUser());
  readonly user = this._user.asReadonly();
  readonly isAuthenticated = computed(() => !!this._user());
  /** The password was set by someone else: only the change-password page is open until it's replaced. */
  readonly mustChangePassword = computed(() => !!this._user()?.mustChangePassword);

  /** Whether the signed-in user holds a permission. The API checks every request itself; this only shapes the UI. */
  can(permission: string): boolean {
    return this._user()?.permissions?.includes(permission) ?? false;
  }

  /**
   * Where a signed-in user starts: the change-password page while the password is temporary,
   * the dashboard for whoever may see sales figures, the till for everyone else.
   */
  landingRoute(): string {
    if (this.mustChangePassword()) return '/change-password';
    // Sessions cached before permissions were sent have no list: keep their old start page.
    const permissions = this._user()?.permissions;
    return !permissions || permissions.includes('reports.sales') ? '/dashboard' : '/pos';
  }

  login(payload: LoginPayload): Observable<AuthResult> {
    return this.api.post<AuthResult>('auth/login', payload).pipe(tap(r => this.persist(r)));
  }

  register(payload: RegisterPayload): Observable<AuthResult> {
    return this.api.post<AuthResult>('auth/register', payload).pipe(tap(r => this.persist(r)));
  }

  /** Saves the signed-in user's UI language on the server and in the cached user. */
  updatePreferredLanguage(language: AppLanguage): Observable<boolean> {
    return this.api.put<boolean>('auth/me/preferences', { preferredLanguage: language }).pipe(
      tap(() => {
        const user = this._user();
        if (user) this.storeUser({ ...user, preferredLanguage: language });
      })
    );
  }

  /** Changes the user's own password. Their other sessions end; this one gets a fresh token. */
  changePassword(payload: ChangePasswordPayload): Observable<AuthResult> {
    return this.api.put<AuthResult>('auth/me/password', payload).pipe(tap(r => this.persist(r)));
  }

  /** The server said the password is temporary (e.g. reset while signed in): remember it. */
  markPasswordChangeRequired(): void {
    const user = this._user();
    if (user && !user.mustChangePassword) this.storeUser({ ...user, mustChangePassword: true });
  }

  logout(): void {
    localStorage.removeItem(TOKEN_KEY);
    localStorage.removeItem(USER_KEY);
    this._user.set(null);
    this.media.clear();
  }

  get token(): string | null {
    return localStorage.getItem(TOKEN_KEY);
  }

  private persist(result: AuthResult): void {
    localStorage.setItem(TOKEN_KEY, result.token);
    this.media.clear();
    this.storeUser(result.user);
  }

  private storeUser(user: AuthUser): void {
    localStorage.setItem(USER_KEY, JSON.stringify(user));
    this._user.set(user);
  }

  private readUser(): AuthUser | null {
    const raw = localStorage.getItem(USER_KEY);
    if (!raw) return null;
    try { return JSON.parse(raw) as AuthUser; } catch { return null; }
  }
}
