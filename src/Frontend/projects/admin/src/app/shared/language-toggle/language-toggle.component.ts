import { Component, computed, inject } from '@angular/core';
import { TranslocoDirective } from '@jsverse/transloco';
import { AdminLanguageService } from '../../core/admin-language.service';

/** One button that switches between English and Arabic, labelled in the language it switches to. */
@Component({
  selector: 'admin-language-toggle',
  imports: [TranslocoDirective],
  template: `
    <ng-container *transloco="let t">
      <button type="button" class="lang-toggle" [attr.lang]="other()" (click)="switch()"
              [attr.aria-label]="t('language.switchTo', { language: t('language.' + other()) })">
        {{ t('language.' + other()) }}
      </button>
    </ng-container>`,
  styles: [`
    .lang-toggle {
      height: 34px; padding: 0 14px; border-radius: 999px; cursor: pointer;
      background: transparent; color: var(--text-secondary); font-size: 13px; font-weight: 500;
      border: 1px solid var(--border-hover);
      &:hover { color: var(--text-primary); border-color: var(--border-input); }
    }`],
})
export class LanguageToggleComponent {
  private language = inject(AdminLanguageService);
  readonly other = computed(() => (this.language.current() === 'ar' ? 'en' : 'ar'));

  switch(): void {
    void this.language.switchTo(this.other());
  }
}
