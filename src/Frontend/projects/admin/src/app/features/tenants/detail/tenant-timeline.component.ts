import { Component, inject, input, signal, effect, untracked } from '@angular/core';
import { TranslocoDirective } from '@jsverse/transloco';
import { ErrorMessageService } from '@pms/core/i18n/error-message.service';
import { ADMIN_PAGE_SIZE } from '../../../core/admin-constants';
import { PagedResult, TenantEvent } from '../../../core/tenant.models';
import { TenantsApiService } from '../../../core/tenants-api.service';
import { AdminDatePipe } from '../../../shared/admin-date.pipe';
import { AdminPagerComponent } from '../../../shared/admin-pager.component';

/** What the admins did to the shop and its users, newest first. */
@Component({
  selector: 'admin-tenant-timeline',
  imports: [TranslocoDirective, AdminDatePipe, AdminPagerComponent],
  template: `
    <ng-container *transloco="let t">
      <section class="card timeline-card">
        @if (error(); as message) {
          <div class="empty-state error" role="alert">
            <div>{{ message }}</div>
            <button type="button" class="btn-ghost retry" (click)="load()">{{ t('common.tryAgain') }}</button>
          </div>
        } @else if (result(); as r) {
          @if (r.items.length === 0) {
            <p class="empty-state">{{ t('timeline.none') }}</p>
          } @else {
            <ol class="timeline" data-testid="timeline">
              @for (e of r.items; track e.id) {
                <li class="event">
                  <span class="event-mark" [class]="'event-mark ' + tone(e.action)" aria-hidden="true"></span>
                  <div class="event-body">
                    <p class="event-what">
                      {{ t('timeline.action.' + e.action) }}
                      @if (e.userName) { <bdi class="event-user">{{ e.userName }}</bdi> }
                    </p>
                    @if (e.reasonCode) { <p class="event-reason">{{ t('tenants.suspendReason.' + e.reasonCode) }}</p> }
                    @switch (e.action) {
                      @case ('subscription.changed') {
                        <p class="event-reason">{{ t('timeline.change', { from: cycleOf(e.from, t), to: cycleOf(e.to, t) }) }}</p>
                      }
                      @case ('payment.confirmed') {
                        <p class="event-reason">{{ t('timeline.ends', { from: (e.from ? (e.from | adminDate:'date') : '—'), to: (e.to | adminDate:'date') }) }}</p>
                      }
                      @case ('payment.recorded') {
                        <p class="event-reason">{{ t('timeline.ends', { from: (e.from ? (e.from | adminDate:'date') : '—'), to: (e.to | adminDate:'date') }) }}</p>
                      }
                      @case ('subscription.extended') {
                        <p class="event-reason">{{ t('timeline.ends', { from: (e.from ? (e.from | adminDate:'date') : '—'), to: (e.to | adminDate:'date') }) }}</p>
                      }
                      @case ('subscription.trialStarted') {
                        <p class="event-reason">{{ t('timeline.trial', { days: e.from, to: (e.to | adminDate:'date') }) }}</p>
                      }
                    }
                    @if (e.note) { <p class="event-note data">{{ e.note }}</p> }
                    <p class="event-meta">
                      {{ e.at | adminDate }}
                      @if (e.adminName) { · {{ t('timeline.by') }} <bdi>{{ e.adminName }}</bdi> }
                    </p>
                  </div>
                </li>
              }
            </ol>
            <admin-pager [page]="r.page" [total]="r.totalCount" [pageSize]="pageSize" (pageChange)="page = $event; load()" />
          }
        } @else {
          <p class="empty-state" role="status">{{ t('common.loading') }}</p>
        }
      </section>
    </ng-container>`,
  styles: [`
    .timeline-card { overflow: hidden; }
    .retry { margin-block-start: 8px; }
    .timeline { list-style: none; padding: 8px 20px; }
    .event { display: grid; grid-template-columns: 12px 1fr; gap: 14px; padding-block: 14px; border-block-end: 1px solid var(--border-default); }
    .event:last-child { border-block-end: 0; }
    .event-mark { inline-size: 10px; block-size: 10px; border-radius: 50%; margin-block-start: 5px; background: var(--text-muted); }
    .event-mark.bad { background: var(--color-error); }
    .event-mark.good { background: var(--color-success); }
    .event-mark.info { background: var(--color-primary-light); }
    .event-what { font-size: 14px; font-weight: 600; }
    .event-user { font-weight: 400; color: var(--text-secondary); margin-inline-start: 4px; }
    .event-reason { font-size: 13px; color: var(--text-secondary); margin-block-start: 4px; }
    .event-note { font-size: 13px; color: var(--text-primary); margin-block-start: 6px; white-space: pre-line; }
    .event-meta { font-size: 12px; color: var(--text-muted); margin-block-start: 6px; }`],
})
export class TenantTimelineComponent {
  private api = inject(TenantsApiService);
  private errors = inject(ErrorMessageService);

  readonly tenantId = input.required<string>();
  /** Changes when the shop changed, to reload. */
  readonly reload = input(0);

  readonly pageSize = ADMIN_PAGE_SIZE;
  readonly result = signal<PagedResult<TenantEvent> | null>(null);
  readonly error = signal<string | null>(null);
  page = 1;

  /** A `plan|cycle` pair as the timeline says it, translated ("—" when there was none). */
  cycleOf(value: string | null, t: (key: string) => string): string {
    const [plan, cycle] = value?.split('|') ?? [];
    if (!plan || !cycle) return '—';
    return `${t('subscription.planCode.' + plan)} (${t('subscription.cycle.' + cycle)})`;
  }

  constructor() {
    effect(() => { this.reload(); untracked(() => { this.page = 1; this.load(); }); });
  }

  load(): void {
    this.error.set(null);
    this.api.events(this.tenantId(), this.page).subscribe({
      next: r => this.result.set(r),
      error: e => this.error.set(this.errors.message(e)),
    });
  }

  tone(action: string): string {
    if (action === 'tenant.suspended' || action === 'user.disabled' || action === 'payment.rejected') return 'bad';
    if (action === 'tenant.resumed' || action === 'user.enabled' || action === 'payment.confirmed' || action === 'payment.recorded') return 'good';
    return 'info';
  }
}
