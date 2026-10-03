import { Component, computed, inject } from '@angular/core';
import { TranslocoPipe } from '@jsverse/transloco';
import { LanguageService } from '../../../core/i18n/language.service';
import { AppLanguage } from '../../../core/models/auth.models';

/** Toggles between English and Arabic. Shows the language you'd switch TO, in that language. */
@Component({
  selector: 'app-language-switcher',
  standalone: true,
  imports: [TranslocoPipe],
  template: `
    <button type="button" class="lang-switch" (click)="toggle()"
            [attr.lang]="target()"
            [title]="'language.switchTo' | transloco: { name: targetName() }"
            [attr.aria-label]="'language.switchTo' | transloco: { name: targetName() }">
      <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" width="16" height="16" aria-hidden="true">
        <circle cx="12" cy="12" r="10"/>
        <path d="M2 12h20M12 2a15.3 15.3 0 0 1 4 10 15.3 15.3 0 0 1-4 10 15.3 15.3 0 0 1-4-10 15.3 15.3 0 0 1 4-10z"/>
      </svg>
      <span>{{ targetName() }}</span>
    </button>
  `,
  styles: [`
    .lang-switch {
      display: inline-flex;
      align-items: center;
      gap: 6px;
      height: 36px;
      padding-inline: 12px;
      border: 1px solid var(--border-default);
      border-radius: var(--radius-sm);
      background: var(--bg-input);
      color: var(--text-secondary);
      font: inherit;
      font-size: 13px;
      font-weight: 500;
      cursor: pointer;
      transition: border-color 150ms ease, color 150ms ease;
    }
    .lang-switch:hover { border-color: var(--border-hover); color: var(--text-primary); }
    .lang-switch:focus-visible { outline: none; box-shadow: var(--shadow-focus); }
    .lang-switch:active { transform: scale(0.97); }
  `]
})
export class LanguageSwitcherComponent {
  private language = inject(LanguageService);

  readonly target = computed<AppLanguage>(() => (this.language.current() === 'ar' ? 'en' : 'ar'));
  // Native names never get translated: an Arabic speaker stuck in English must still find "العربية".
  readonly targetName = computed(() => (this.target() === 'ar' ? 'العربية' : 'English'));

  toggle(): void {
    void this.language.switchTo(this.target());
  }
}
