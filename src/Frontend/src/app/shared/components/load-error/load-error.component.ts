import { Component, input, output } from '@angular/core';
import { TranslocoDirective } from '@jsverse/transloco';

/** What failed to load, already translated, with "Try again". */
@Component({
  selector: 'app-load-error',
  standalone: true,
  imports: [TranslocoDirective],
  template: `
    <div class="empty-state error" role="alert" *transloco="let t">
      <div>{{ message() }}</div>
      <button type="button" class="btn-ghost retry-btn" (click)="retry.emit()">{{ t('common.retry') }}</button>
    </div>`,
  styles: `.retry-btn { margin-block-start: 8px; }`,
})
export class LoadErrorComponent {
  message = input.required<string | null>();
  retry = output<void>();
}
