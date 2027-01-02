import { Component, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { ErrorMessageService } from '@pms/core/i18n/error-message.service';
import { DialogDirective } from '@pms/shared/directives/dialog.directive';
import { EXTEND_MONTH_CHOICES, MAX_ADMIN_NOTE, MAX_SUBSCRIPTION_DAYS } from '../../../core/admin-constants';
import { BILLING_CYCLES, BillingCycle, Plan, TenantDetail } from '../../../core/tenant.models';
import { TenantsApiService } from '../../../core/tenants-api.service';
import { AdminDatePipe } from '../../../shared/admin-date.pipe';
import { AdminNumberPipe } from '../../../shared/admin-number.pipe';
import { AdminMoneyPipe } from '../../../shared/admin-money.pipe';

type Dialog = 'change' | 'extend' | 'trial';
type ExtendBy = 'month' | 'year' | 'until';

/**
 * A shop's subscription: its plan and cycle, where it stands and until when; and the admin's three
 * changes, each in a dialog: move to another plan or cycle, set when the paid period ends (a month
 * more, a year more, or a day), or give a new free trial. Each change goes in the shop's timeline.
 */
@Component({
  selector: 'admin-tenant-subscription',
  imports: [TranslocoDirective, FormsModule, DialogDirective, AdminDatePipe, AdminNumberPipe, AdminMoneyPipe],
  template: `
    <ng-container *transloco="let t">
      @if (shop(); as s) {
        @let sub = s.subscription;
        <div class="sub-head">
          <span class="badge" [class.badge-success]="sub.state === 'active' || sub.state === 'trial'"
                [class.badge-warning]="sub.state === 'grace'" [class.badge-error]="sub.state === 'expired' || sub.state === 'suspended'"
                data-testid="subscription-state">
            <span class="badge-dot"></span>{{ t('subscription.state.' + sub.state) }}
          </span>
          @if (sub.endsAt && sub.state !== 'expired' && sub.state !== 'suspended') {
            <span class="days">{{ t('subscription.daysLeft', { days: (sub.daysLeft | adminNumber) }) }}</span>
          }
        </div>
        <dl class="facts">
          <div><dt>{{ t('subscription.plan') }}</dt><dd class="data">{{ planName(sub.planNameAr, sub.planNameEn) || t('subscription.noRow') }}</dd></div>
          <div><dt>{{ t('subscription.cycleLabel') }}</dt><dd>{{ sub.cycle ? t('subscription.cycle.' + sub.cycle) : '—' }}</dd></div>
          <div><dt>{{ t(sub.status === 'trial' ? 'subscription.trialEnds' : 'subscription.periodEnds') }}</dt>
            <dd data-testid="subscription-ends">{{ sub.endsAt ? (sub.endsAt | adminDate) : t('subscription.noEnd') }}</dd></div>
          <div><dt>{{ t('subscription.graceEnds') }}</dt><dd>{{ sub.graceEndsAt | adminDate }}</dd></div>
        </dl>
        <div class="actions">
          <button type="button" class="btn-secondary" (click)="open('change')" data-testid="change-subscription">{{ t('subscription.change.action') }}</button>
          <button type="button" class="btn-primary" (click)="open('extend')" [disabled]="sub.cycle === 'none' || !sub.status"
                  data-testid="extend-subscription">{{ t('subscription.extend.action') }}</button>
          <button type="button" class="btn-secondary" (click)="open('trial')" [disabled]="!sub.status" data-testid="start-trial">{{ t('subscription.trial.action') }}</button>
        </div>
        @if (sub.cycle === 'none') { <p class="hint">{{ t('subscription.noEndHint') }}</p> }
        @if (done(); as key) { <div class="auth-success" role="status" data-testid="subscription-done">{{ t(key) }}</div> }

        @if (dialog(); as kind) {
          <div class="modal-overlay open" (click)="$event.target === $event.currentTarget ? close() : null">
            <div class="modal-panel" appDialog (dialogClose)="close()">
              <form (ngSubmit)="confirm()" novalidate>
                <div class="modal-header">
                  <div class="modal-title">{{ t('subscription.' + kind + '.title') }}</div>
                  <button type="button" class="modal-close" (click)="close()" [attr.aria-label]="t('common.close')">
                    <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true"><line x1="18" y1="6" x2="6" y2="18"/><line x1="6" y1="6" x2="18" y2="18"/></svg>
                  </button>
                </div>
                <div class="modal-body">
                  <p class="dialog-lead">{{ t('subscription.' + kind + '.lead', { name: s.name }) }}</p>
                  @switch (kind) {
                    @case ('change') {
                      <div class="form-group">
                        <label class="form-label" for="plan">{{ t('subscription.plan') }}</label>
                        <select class="form-input" id="plan" name="plan" [(ngModel)]="planId">
                          @for (p of plans(); track p.id) {
                            <option [value]="p.id" [disabled]="!p.isActive && p.id !== sub.planId">{{ planName(p.nameAr, p.nameEn) }}</option>
                          }
                        </select>
                      </div>
                      <fieldset class="choices">
                        <legend class="form-label">{{ t('subscription.cycleLabel') }}</legend>
                        @for (c of cycles; track c) {
                          <label class="choice">
                            <input type="radio" name="cycle" [value]="c" [(ngModel)]="cycle" [disabled]="!cycleOffered(c)">
                            {{ t('subscription.cycle.' + c) }}
                            @if (priceOf(c); as p) { <span class="price">{{ p.value | adminMoney: p.currency }}</span> }
                          </label>
                        }
                      </fieldset>
                      <p class="hint">{{ t('subscription.change.hint') }}</p>
                    }
                    @case ('extend') {
                      <fieldset class="choices">
                        <legend class="form-label">{{ t('subscription.extend.how') }}</legend>
                        <label class="choice"><input type="radio" name="by" value="month" [(ngModel)]="extendBy"> {{ t('subscription.extend.month') }}</label>
                        <label class="choice"><input type="radio" name="by" value="year" [(ngModel)]="extendBy"> {{ t('subscription.extend.year') }}</label>
                        <label class="choice"><input type="radio" name="by" value="until" [(ngModel)]="extendBy"> {{ t('subscription.extend.until') }}</label>
                      </fieldset>
                      @if (extendBy === 'until') {
                        <div class="form-group">
                          <label class="form-label" for="until">{{ t('subscription.extend.day') }}</label>
                          <input class="form-input" type="date" id="until" name="until" [(ngModel)]="until" required>
                          <p class="hint">{{ t('subscription.extend.dayHint') }}</p>
                        </div>
                      }
                    }
                    @case ('trial') {
                      <div class="form-group">
                        <label class="form-label" for="days">{{ t('subscription.trial.days') }}</label>
                        <input class="form-input days-input" type="number" id="days" name="days" [(ngModel)]="days" min="1" [attr.max]="maxDays" required>
                      </div>
                    }
                  }
                  <div class="form-group">
                    <label class="form-label" for="sub-note">{{ t('tenants.dialog.note') }}</label>
                    <textarea class="form-input note-input" id="sub-note" name="note" [(ngModel)]="note" [attr.maxlength]="maxNote" rows="2" dir="auto"></textarea>
                  </div>
                  @if (dialogError(); as message) { <div class="auth-error" role="alert">{{ message }}</div> }
                </div>
                <div class="modal-footer">
                  <button type="button" class="btn-secondary" (click)="close()">{{ t('common.cancel') }}</button>
                  <button type="submit" class="btn-primary" [disabled]="saving()" data-testid="confirm-subscription">
                    {{ saving() ? t('common.saving') : t('subscription.' + kind + '.confirm') }}
                  </button>
                </div>
              </form>
            </div>
          </div>
        }
      }
    </ng-container>
  `,
  styles: [`
    .sub-head { display: flex; gap: 12px; align-items: center; margin-block-end: 16px; }
    .days { color: var(--text-secondary); }
    .facts { display: grid; grid-template-columns: repeat(auto-fit, minmax(200px, 1fr)); gap: 12px; margin: 0 0 16px; }
    .facts dt { color: var(--text-secondary); font-size: 12px; }
    .facts dd { margin: 2px 0 0; }
    .actions { display: flex; gap: 10px; flex-wrap: wrap; }
    .hint { color: var(--text-secondary); font-size: 13px; margin: 8px 0 0; }
    .choices { border: 0; padding: 0; margin: 0 0 12px; display: grid; gap: 8px; }
    .choice { display: flex; gap: 8px; align-items: center; }
    .price { color: var(--text-secondary); margin-inline-start: auto; }
    .days-input { max-width: 140px; }
    .note-input { resize: vertical; }
    .auth-success { margin-block-start: 12px; }
  `],
})
export class TenantSubscriptionComponent {
  private api = inject(TenantsApiService);
  private errors = inject(ErrorMessageService);
  private transloco = inject(TranslocoService);

  readonly shop = input.required<TenantDetail>();
  /** The shop after a change, for the page to show (and its timeline to reload). */
  readonly changed = output<TenantDetail>();

  readonly cycles = BILLING_CYCLES;
  readonly maxNote = MAX_ADMIN_NOTE;
  readonly maxDays = MAX_SUBSCRIPTION_DAYS;
  readonly plans = signal<Plan[]>([]);
  readonly dialog = signal<Dialog | null>(null);
  readonly saving = signal(false);
  readonly dialogError = signal<string | null>(null);
  readonly done = signal<string | null>(null);

  planId = '';
  cycle: BillingCycle = 'monthly';
  extendBy: ExtendBy = 'month';
  until = '';
  days = 14;
  note = '';

  planName(ar: string | null, en: string | null): string {
    return (this.transloco.getActiveLang() === 'ar' ? ar : en) ?? '';
  }

  /** A cycle the chosen plan has a price for (no billing is always there). */
  cycleOffered(c: BillingCycle): boolean {
    const plan = this.plans().find(p => p.id === this.planId);
    if (!plan) return false;
    return c === 'none' || (c === 'monthly' ? plan.priceMonthly != null : plan.priceYearly != null);
  }

  priceOf(c: BillingCycle): { value: number; currency: string } | null {
    const plan = this.plans().find(p => p.id === this.planId);
    const value = c === 'monthly' ? plan?.priceMonthly : c === 'yearly' ? plan?.priceYearly : null;
    return value == null || !plan ? null : { value, currency: plan.currencyCode };
  }

  open(kind: Dialog): void {
    const sub = this.shop().subscription;
    this.note = '';
    this.dialogError.set(null);
    this.done.set(null);
    if (kind === 'change') {
      this.planId = sub.planId ?? '';
      this.cycle = sub.cycle ?? 'monthly';
      this.api.plans().subscribe({
        next: r => { this.plans.set(r.items); if (!this.planId) this.planId = r.items[0]?.id ?? ''; },
        error: e => this.dialogError.set(this.errors.message(e)),
      });
    }
    if (kind === 'extend') { this.extendBy = 'month'; this.until = ''; }
    if (kind === 'trial') this.days = 14;
    this.dialog.set(kind);
  }

  close(): void {
    if (!this.saving()) this.dialog.set(null);
  }

  confirm(): void {
    const kind = this.dialog();
    if (!kind || this.saving()) return;
    const id = this.shop().id;
    const call = kind === 'change'
      ? this.api.changeSubscription(id, this.planId, this.cycle, this.note)
      : kind === 'extend'
        ? this.api.extend(id, this.extendBy === 'until' ? { until: this.until } : { months: EXTEND_MONTH_CHOICES[this.extendBy] }, this.note)
        : this.api.startTrial(id, Number(this.days), this.note);
    if (kind === 'extend' && this.extendBy === 'until' && !this.until) {
      this.dialogError.set(this.transloco.translate('subscription.extend.missingDay'));
      return;
    }
    this.saving.set(true);
    this.dialogError.set(null);
    call.subscribe({
      next: t => {
        this.saving.set(false);
        this.dialog.set(null);
        this.done.set('subscription.' + kind + '.done');
        this.changed.emit(t);
      },
      error: e => { this.saving.set(false); this.dialogError.set(this.errors.message(e)); },
    });
  }
}
