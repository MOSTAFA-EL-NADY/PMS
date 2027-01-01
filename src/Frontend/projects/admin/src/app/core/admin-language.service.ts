import { DOCUMENT } from '@angular/common';
import { Injectable, inject, signal } from '@angular/core';
import { TranslocoService } from '@jsverse/transloco';
import { Observable, firstValueFrom } from 'rxjs';
import { AdminLanguage } from './models';

const LANG_KEY = 'pms_admin_lang';
export const ADMIN_LANGUAGES: readonly AdminLanguage[] = ['en', 'ar'];

/**
 * The admin app's language: the last choice on this device, else the browser's. It sets <html lang>
 * and <html dir>, so the whole panel turns right-to-left in Arabic.
 */
@Injectable({ providedIn: 'root' })
export class AdminLanguageService {
  private transloco = inject(TranslocoService);
  private document = inject(DOCUMENT);
  private readonly _current = signal<AdminLanguage>('en');
  readonly current = this._current.asReadonly();

  init(): Promise<void> {
    return this.switchTo(this.deviceLanguage());
  }

  async switchTo(language: AdminLanguage): Promise<void> {
    await firstValueFrom(this.transloco.load(language) as Observable<unknown>);
    this.transloco.setActiveLang(language);
    this._current.set(language);
    try { localStorage.setItem(LANG_KEY, language); } catch { /* storage unavailable */ }
    this.document.documentElement.lang = language;
    this.document.documentElement.dir = language === 'ar' ? 'rtl' : 'ltr';
  }

  private deviceLanguage(): AdminLanguage {
    let saved: string | null = null;
    try { saved = localStorage.getItem(LANG_KEY); } catch { /* storage unavailable */ }
    if (saved && ADMIN_LANGUAGES.includes(saved as AdminLanguage)) return saved as AdminLanguage;
    const browser = (navigator.language || 'en').slice(0, 2).toLowerCase();
    return ADMIN_LANGUAGES.includes(browser as AdminLanguage) ? (browser as AdminLanguage) : 'en';
  }
}
