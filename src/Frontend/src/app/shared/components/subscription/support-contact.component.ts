import { Component, input } from '@angular/core';
import { TranslocoDirective } from '@jsverse/transloco';
import { SupportInfo } from '../../../core/subscription/subscription.models';

/**
 * PMS support's phone, WhatsApp and email, each a link the device opens (call, chat, mail). Shows a
 * plain line when none is set yet. The details are what the platform admin typed in its settings.
 */
@Component({
  selector: 'app-support-contact',
  standalone: true,
  imports: [TranslocoDirective],
  template: `
    <div class="support" *transloco="let t" data-testid="support-contact">
      @if (info(); as s) {
        @if (s.phone || s.whatsApp || s.email) {
          <ul class="support-list">
            @if (s.phone) { <li><span class="label">{{ t('subscription.support.phone') }}</span> <a [href]="'tel:' + digits(s.phone)" dir="ltr">{{ s.phone }}</a></li> }
            @if (s.whatsApp) {
              <li><span class="label">{{ t('subscription.support.whatsApp') }}</span>
                <a [href]="'https://wa.me/' + digits(s.whatsApp)" target="_blank" rel="noopener" dir="ltr">{{ s.whatsApp }}</a></li>
            }
            @if (s.email) { <li><span class="label">{{ t('subscription.support.email') }}</span> <a [href]="'mailto:' + s.email" dir="ltr">{{ s.email }}</a></li> }
          </ul>
        } @else {
          <p class="none">{{ t('subscription.support.none') }}</p>
        }
      }
    </div>
  `,
  styles: [`
    .support-list { list-style: none; margin: 0; padding: 0; display: grid; gap: 6px; }
    .label { color: var(--text-secondary); margin-inline-end: 6px; }
    a { color: var(--color-primary-light); font-weight: 600; }
    .none { color: var(--text-secondary); margin: 0; }
  `]
})
export class SupportContactComponent {
  readonly info = input<SupportInfo | null>(null);

  /** The number as a link wants it: digits only (and a leading +), whatever spaces or dashes were typed. */
  digits(value: string): string {
    const plus = value.trim().startsWith('+') ? '+' : '';
    return plus + value.replace(/\D/g, '');
  }
}
