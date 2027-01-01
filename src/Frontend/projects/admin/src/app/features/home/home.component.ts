import { Component, inject } from '@angular/core';
import { TranslocoDirective } from '@jsverse/transloco';
import { AdminAuthService } from '../../core/admin-auth.service';
import { AdminDatePipe } from '../../shared/admin-date.pipe';

/**
 * The panel's first screen. Shops, their users, subscriptions and payments come in the next steps
 * (docs/admin-app-plan.md); until then it shows the signed-in account, and no button for what isn't built.
 */
@Component({
  selector: 'admin-home',
  imports: [TranslocoDirective, AdminDatePipe],
  template: `
    <ng-container *transloco="let t">
      <h1 class="page-title">{{ t('home.title') }}</h1>
      @if (admin(); as a) {
        <p class="home-welcome">{{ t('home.welcome', { name: a.name }) }}</p>
        <dl class="home-facts">
          <div><dt>{{ t('fields.email') }}</dt><dd dir="ltr">{{ a.email }}</dd></div>
          <div><dt>{{ t('home.lastSignIn') }}</dt><dd>{{ a.lastLoginAt | adminDate }}</dd></div>
        </dl>
      }
      <p class="home-next">{{ t('home.next') }}</p>
    </ng-container>`,
  styles: [`
    .home-welcome { margin-block: 8px 28px; font-size: 16px; color: var(--text-secondary); }
    .home-facts { display: grid; grid-template-columns: repeat(auto-fit, minmax(220px, 1fr)); gap: 16px; max-inline-size: 640px; }
    .home-facts div { padding: 16px 18px; border-radius: var(--radius-md); background: var(--bg-card); border: 1px solid var(--border-default); }
    dt { font-size: 12px; color: var(--text-muted); margin-block-end: 6px; }
    dd { font-size: 15px; font-weight: 600; overflow-wrap: anywhere; text-align: start; }
    .home-next { margin-block-start: 32px; max-inline-size: 60ch; font-size: 14px; line-height: 1.6; color: var(--text-muted); }`],
})
export class HomeComponent {
  readonly admin = inject(AdminAuthService).admin;
}
