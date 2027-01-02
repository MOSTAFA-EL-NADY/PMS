import { Injectable, computed, inject, signal } from '@angular/core';
import { Observable, tap } from 'rxjs';
import { ApiService } from '../api/api.service';
import { MediaService } from '../media/media.service';
import { SCREEN_PERMISSIONS, START_SCREENS, screenOf } from './screen-permissions';
import { AppLanguage, AuthResult, AuthUser, ChangePasswordPayload, LoginPayload, RegisterPayload } from '../models/auth.models';
import { browserTimeZone } from '../time/zoned-date';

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
  /** The shop's subscription (web edition), as `/me` last said; null until it has. */
  readonly subscription = computed(() => this._user()?.subscription ?? null);
  /** Only the renewal and support page opens (the API refuses the rest with SUBSCRIPTION.EXPIRED). */
  readonly subscriptionExpired = computed(() => this.subscription()?.state === 'expired');
  /**
   * The one branch this user sells at, or null for every branch. A cashier is tied to the branch on
   * their record; managers and owners are not. Mirrors `StoreBinding` (Application/Common/Security);
   * the API refuses another branch with `AUTH.STORE_NOT_ALLOWED`.
   */
  readonly boundStoreId = computed(() => {
    const user = this._user();
    return user?.role === 'Cashier' ? user.storeId ?? null : null;
  });

  /**
   * Whether the signed-in user holds a permission. The API checks every request itself; this only
   * shapes the UI. A session cached before permissions were sent has no list: everything stays
   * offered until `refresh()` brings it (the API still refuses what isn't allowed).
   */
  can(permission: string): boolean {
    const permissions = this._user()?.permissions;
    return !permissions || permissions.includes(permission);
  }

  /** Whether the user holds any one of `permissions`. */
  canAny(permissions: readonly string[]): boolean {
    return permissions.some(p => this.can(p));
  }

  /** Whether the screen at `path` is open to this user (screens without a rule are open to everyone signed in). */
  canOpen(path: string): boolean {
    const needs = SCREEN_PERMISSIONS[screenOf(path)];
    return !needs || this.canAny(needs);
  }

  /**
   * Where a signed-in user starts: the change-password page while the password is temporary,
   * otherwise the first screen they may open (the dashboard for whoever sees sales figures, the
   * till for a cashier).
   */
  landingRoute(): string {
    if (this.mustChangePassword()) return '/change-password';
    const screen = START_SCREENS.find(s => this.canOpen('/' + s));
    return screen ? '/' + screen : '/change-password';
  }

  /** Reloads the signed-in user (role, permissions, branch) from `/me`, e.g. after the owner changed their role. */
  refresh(): Observable<AuthUser> {
    return this.api.get<AuthUser>('auth/me').pipe(tap(user => this.storeUser(user)));
  }

  private refreshing = false;

  /**
   * The API refused something as not allowed: the role may have changed since sign-in, so reload
   * the permissions once (several refusals at the same moment share one reload).
   */
  refreshAfterRefusal(): void {
    if (this.refreshing || !this.token) return;
    this.refreshing = true;
    this.refresh().subscribe({ next: () => this.refreshing = false, error: () => this.refreshing = false });
  }

  login(payload: LoginPayload): Observable<AuthResult> {
    return this.api.post<AuthResult>('auth/login', payload).pipe(tap(r => this.persist(r)));
  }

  register(payload: RegisterPayload): Observable<AuthResult> {
    // The browser's zone becomes the business's main zone (changeable later in Settings → General).
    return this.api.post<AuthResult>('auth/register', { ...payload, timeZone: payload.timeZone ?? browserTimeZone() })
      .pipe(tap(r => this.persist(r)));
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

  /** After the owner renames the business: the app bar, receipts and exports follow at once. */
  setTenantName(tenantName: string): void {
    const user = this._user();
    if (user) this.storeUser({ ...user, tenantName });
  }

  /** Keeps the business's new main time zone in the cached user (after Settings → General saved it). */
  setMainTimeZone(timeZone: string): void {
    const user = this._user();
    if (user) this.storeUser({ ...user, timeZone });
  }

  /** The API refused a request because the subscription expired: remember it until `/me` says otherwise. */
  markSubscriptionExpired(): void {
    const user = this._user();
    if (!user || user.subscription?.state === 'expired') return;
    this.storeUser({ ...user, subscription: { ...(user.subscription ?? { daysLeft: 0, showWarning: false }), state: 'expired', daysLeft: 0 } });
  }

  /** Changes the user's own password. Their other sessions end; this one gets a fresh token. */
  changePassword(payload: ChangePasswordPayload): Observable<AuthResult> {
    return this.api.put<AuthResult>('auth/me/password', payload).pipe(tap(r => this.persist(r)));
  }

  /** Asks for a "reset your password" email. Answers the same whether or not the email has an account. */
  forgotPassword(email: string): Observable<unknown> {
    return this.api.post<boolean>('auth/forgot-password', { email });
  }

  /** Sets a new password with the token from the emailed link; the user then signs in with it. */
  resetPassword(token: string, newPassword: string): Observable<unknown> {
    return this.api.post<boolean>('auth/reset-password', { token, newPassword });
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
