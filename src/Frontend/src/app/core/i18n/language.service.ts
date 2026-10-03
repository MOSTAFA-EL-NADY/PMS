import { DOCUMENT } from '@angular/common';
import { Injectable, effect, inject, signal } from '@angular/core';
import { TranslocoService } from '@jsverse/transloco';
import { Observable, firstValueFrom } from 'rxjs';
import { AuthService } from '../auth/auth.service';
import { AppLanguage } from '../models/auth.models';

const LANG_KEY = 'pms_lang';
export const SUPPORTED_LANGUAGES: readonly AppLanguage[] = ['en', 'ar'];
const RTL_LANGUAGES: readonly AppLanguage[] = ['ar'];

/**
 * Owns the active UI language. Language is a per-user preference: once signed in, the user's
 * saved `preferredLanguage` wins; before sign-in we use the last choice on this device, then the
 * browser language. Switching while signed in is saved to the server.
 */
@Injectable({ providedIn: 'root' })
export class LanguageService {
  private transloco = inject(TranslocoService);
  private auth = inject(AuthService);
  private document = inject(DOCUMENT);

  private _current = signal<AppLanguage>('en');
  readonly current = this._current.asReadonly();

  constructor() {
    // A different user signing in (or a cached session) brings their own language with them.
    effect(() => {
      const preferred = this.auth.user()?.preferredLanguage;
      if (preferred && preferred !== this._current()) void this.apply(preferred);
    });
  }

  /** Called once at startup so the first render already has translations and the right direction. */
  init(): Promise<void> {
    return this.apply(this.auth.user()?.preferredLanguage ?? this.deviceLanguage());
  }

  /** User-initiated switch: applies immediately and, when signed in, saves it to their profile. */
  async switchTo(language: AppLanguage): Promise<void> {
    await this.apply(language);
    if (this.auth.isAuthenticated()) {
      await firstValueFrom(this.auth.updatePreferredLanguage(language)).catch(() => {
        // Not fatal: the UI already switched and the choice is remembered on this device.
      });
    }
  }

  isRtl(language: AppLanguage = this._current()): boolean {
    return RTL_LANGUAGES.includes(language);
  }

  private async apply(language: AppLanguage): Promise<void> {
    await firstValueFrom(this.transloco.load(language) as Observable<unknown>);
    this.transloco.setActiveLang(language);
    this._current.set(language);
    this.remember(language);

    const html = this.document.documentElement;
    html.lang = language;
    html.dir = this.isRtl(language) ? 'rtl' : 'ltr';
  }

  private deviceLanguage(): AppLanguage {
    const saved = this.read();
    if (saved && SUPPORTED_LANGUAGES.includes(saved as AppLanguage)) return saved as AppLanguage;
    const browser = (navigator.language || 'en').slice(0, 2).toLowerCase();
    return SUPPORTED_LANGUAGES.includes(browser as AppLanguage) ? (browser as AppLanguage) : 'en';
  }

  private read(): string | null {
    try { return localStorage.getItem(LANG_KEY); } catch { return null; }
  }

  private remember(language: AppLanguage): void {
    try { localStorage.setItem(LANG_KEY, language); } catch { /* storage unavailable */ }
  }
}
