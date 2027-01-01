import { Injectable, computed, inject, signal } from '@angular/core';
import { Observable, tap } from 'rxjs';
import { AdminApiService } from './admin-api.service';
import { AdminProfile, AdminSession, SignInStep, SignInStepResult, TotpSetup } from './models';

/**
 * The session is kept in sessionStorage: it ends when the tab closes, and other tabs and sites
 * never see it. The step between the password and the code lives in memory only (5 minutes).
 */
const SESSION_KEY = 'pms_admin_session';

@Injectable({ providedIn: 'root' })
export class AdminAuthService {
  private api = inject(AdminApiService);

  private readonly _session = signal<AdminSession | null>(this.read());
  private readonly _step = signal<SignInStepResult | null>(null);

  readonly admin = computed<AdminProfile | null>(() => this._session()?.admin ?? null);
  readonly isSignedIn = computed(() => this._session() !== null && !this.expired(this._session()!.expiresAt));
  readonly step = this._step.asReadonly();

  /** The token to send: the step token during the two-factor step, else the session's. */
  get token(): string | null {
    return this._step()?.stepToken ?? this._session()?.token ?? null;
  }

  hasStep(step: SignInStep): boolean {
    const current = this._step();
    return current !== null && current.next === step && !this.expired(current.expiresAt);
  }

  login(email: string, password: string): Observable<SignInStepResult> {
    return this.api.post<SignInStepResult>('/auth/login', { email, password }).pipe(tap(step => {
      this.clearSession();
      this._step.set(step);
    }));
  }

  startTotpSetup(): Observable<TotpSetup> {
    return this.api.post<TotpSetup>('/auth/totp/setup');
  }

  confirmTotpSetup(code: string): Observable<AdminSession> {
    return this.api.post<AdminSession>('/auth/totp/setup/confirm', { code }).pipe(tap(s => this.start(s)));
  }

  verifyTotp(code: string): Observable<AdminSession> {
    return this.api.post<AdminSession>('/auth/totp', { code }).pipe(tap(s => this.start(s)));
  }

  changePassword(currentPassword: string, newPassword: string): Observable<AdminSession> {
    return this.api.post<AdminSession>('/auth/change-password', { currentPassword, newPassword }).pipe(tap(s => this.start(s)));
  }

  /** Back to the password step (the step token is dropped). */
  cancelStep(): void {
    this._step.set(null);
  }

  signOut(): void {
    this._step.set(null);
    this.clearSession();
  }

  private start(session: AdminSession): void {
    this._step.set(null);
    this._session.set(session);
    try { sessionStorage.setItem(SESSION_KEY, JSON.stringify(session)); } catch { /* storage unavailable */ }
  }

  private clearSession(): void {
    this._session.set(null);
    try { sessionStorage.removeItem(SESSION_KEY); } catch { /* storage unavailable */ }
  }

  private read(): AdminSession | null {
    try {
      const raw = sessionStorage.getItem(SESSION_KEY);
      const session = raw ? (JSON.parse(raw) as AdminSession) : null;
      return session && !this.expired(session.expiresAt) ? session : null;
    } catch {
      return null;
    }
  }

  private expired(expiresAt: string): boolean {
    return Date.parse(expiresAt) <= Date.now();
  }
}
