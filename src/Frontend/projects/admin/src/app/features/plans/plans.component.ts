import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective } from '@jsverse/transloco';
import { ErrorMessageService } from '@pms/core/i18n/error-message.service';
import { DialogDirective } from '@pms/shared/directives/dialog.directive';
import { MAX_PLAN_NAME } from '../../core/admin-constants';
import { Plan } from '../../core/tenant.models';
import { TenantsApiService } from '../../core/tenants-api.service';
import { AdminMoneyPipe } from '../../shared/admin-money.pipe';
import { AdminNumberPipe } from '../../shared/admin-number.pipe';

/**
 * The plans PMS sells: names in Arabic and English, a monthly and a yearly price (empty: that cycle
 * isn't offered), whether it shows on the public page and takes new shops. The saving a year gives
 * is worked out by the server.
 */
@Component({
  selector: 'admin-plans',
  imports: [TranslocoDirective, FormsModule, DialogDirective, AdminMoneyPipe, AdminNumberPipe],
  template: `
    <ng-container *transloco="let t">
      <header class="list-head">
        <h1 class="page-title">{{ t('plans.title') }}</h1>
        <p class="list-sub">{{ t('plans.subtitle') }}</p>
      </header>
      @if (done()) { <div class="auth-success" role="status" data-testid="plan-saved">{{ t('plans.saved') }}</div> }
      <section class="card list-card">
        @if (error(); as message) {
          <div class="empty-state error" role="alert">
            <div>{{ message }}</div>
            <button type="button" class="btn-ghost retry" (click)="load()">{{ t('common.tryAgain') }}</button>
          </div>
        } @else if (plans(); as list) {
          <table class="data-table cards">
            <thead>
              <tr>
                <th>{{ t('plans.columns.name') }}</th>
                <th class="num">{{ t('plans.columns.monthly') }}</th>
                <th class="num">{{ t('plans.columns.yearly') }}</th>
                <th>{{ t('plans.columns.shown') }}</th>
                <th class="num">{{ t('plans.columns.shops') }}</th>
                <th><span class="visually-hidden">{{ t('plans.columns.actions') }}</span></th>
              </tr>
            </thead>
            <tbody>
              @for (p of list; track p.id) {
                <tr [attr.data-testid]="'plan-' + p.code">
                  <td class="cell-title"><bdi class="data">{{ p.nameAr }}</bdi><span class="sub data">{{ p.nameEn }}</span></td>
                  <td class="num" [attr.data-label]="t('plans.columns.monthly')">{{ p.priceMonthly | adminMoney: p.currencyCode }}</td>
                  <td class="num" [attr.data-label]="t('plans.columns.yearly')">
                    {{ p.priceYearly | adminMoney: p.currencyCode }}
                    @if (p.yearlySavingPercent) { <span class="sub">{{ t('plans.saving', { percent: (p.yearlySavingPercent | adminNumber) }) }}</span> }
                  </td>
                  <td [attr.data-label]="t('plans.columns.shown')">
                    {{ p.isActive ? (p.isPublic ? t('plans.public') : t('plans.internal')) : t('plans.off') }}
                  </td>
                  <td class="num" [attr.data-label]="t('plans.columns.shops')">{{ p.shops | adminNumber }}</td>
                  <td class="cell-actions"><button type="button" class="btn-secondary" (click)="edit(p)">{{ t('plans.edit') }}</button></td>
                </tr>
              }
            </tbody>
          </table>
        } @else {
          <p class="empty-state" role="status">{{ t('common.loading') }}</p>
        }
      </section>

      @if (editing(); as p) {
        <div class="modal-overlay open" (click)="$event.target === $event.currentTarget ? close() : null">
          <div class="modal-panel" appDialog (dialogClose)="close()">
            <form (ngSubmit)="save()" novalidate>
              <div class="modal-header">
                <div class="modal-title">{{ t('plans.editTitle') }}</div>
                <button type="button" class="modal-close" (click)="close()" [attr.aria-label]="t('common.close')">
                  <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true"><line x1="18" y1="6" x2="6" y2="18"/><line x1="6" y1="6" x2="18" y2="18"/></svg>
                </button>
              </div>
              <div class="modal-body">
                <div class="form-group">
                  <label class="form-label" for="name-ar">{{ t('plans.nameAr') }}</label>
                  <input class="form-input" id="name-ar" name="nameAr" [(ngModel)]="form.nameAr" [attr.maxlength]="maxName" dir="rtl" required>
                </div>
                <div class="form-group">
                  <label class="form-label" for="name-en">{{ t('plans.nameEn') }}</label>
                  <input class="form-input" id="name-en" name="nameEn" [(ngModel)]="form.nameEn" [attr.maxlength]="maxName" dir="ltr" required>
                </div>
                <div class="row">
                  <div class="form-group">
                    <label class="form-label" for="price-m">{{ t('plans.priceMonthly', { currency: p.currencyCode }) }}</label>
                    <input class="form-input" type="number" id="price-m" name="priceMonthly" [(ngModel)]="form.priceMonthly" min="0" step="0.01" dir="ltr">
                  </div>
                  <div class="form-group">
                    <label class="form-label" for="price-y">{{ t('plans.priceYearly', { currency: p.currencyCode }) }}</label>
                    <input class="form-input" type="number" id="price-y" name="priceYearly" [(ngModel)]="form.priceYearly" min="0" step="0.01" dir="ltr">
                  </div>
                </div>
                <p class="hint">{{ t('plans.priceHint') }}</p>
                <label class="check"><input type="checkbox" name="isActive" [(ngModel)]="form.isActive"> {{ t('plans.isActive') }}</label>
                <label class="check"><input type="checkbox" name="isPublic" [(ngModel)]="form.isPublic"> {{ t('plans.isPublic') }}</label>
                @if (formError(); as message) { <div class="auth-error" role="alert">{{ message }}</div> }
              </div>
              <div class="modal-footer">
                <button type="button" class="btn-secondary" (click)="close()">{{ t('common.cancel') }}</button>
                <button type="submit" class="btn-primary" [disabled]="saving()" data-testid="save-plan">{{ saving() ? t('common.saving') : t('plans.save') }}</button>
              </div>
            </form>
          </div>
        </div>
      }
    </ng-container>
  `,
  styles: [`
    .list-head { margin-block-end: 16px; }
    .list-sub { color: var(--text-secondary); margin: 4px 0 0; }
    .list-card { overflow: hidden; }
    .sub { display: block; font-size: 12px; color: var(--text-secondary); }
    .row { display: grid; grid-template-columns: 1fr 1fr; gap: 12px; }
    .hint { color: var(--text-secondary); font-size: 13px; margin: 0 0 12px; }
    .check { display: flex; gap: 8px; align-items: center; margin-block-end: 8px; }
    .retry { margin-block-start: 8px; }
    .auth-success { margin-block-end: 12px; }
  `],
})
export class PlansComponent {
  private api = inject(TenantsApiService);
  private errors = inject(ErrorMessageService);

  readonly maxName = MAX_PLAN_NAME;
  readonly plans = signal<Plan[] | null>(null);
  readonly error = signal<string | null>(null);
  readonly editing = signal<Plan | null>(null);
  readonly saving = signal(false);
  readonly formError = signal<string | null>(null);
  readonly done = signal(false);
  form = { nameAr: '', nameEn: '', priceMonthly: null as number | null, priceYearly: null as number | null, isPublic: false, isActive: true };

  constructor() { this.load(); }

  load(): void {
    this.error.set(null);
    this.api.plans().subscribe({ next: r => this.plans.set(r.items), error: e => this.error.set(this.errors.message(e)) });
  }

  edit(p: Plan): void {
    this.form = { nameAr: p.nameAr, nameEn: p.nameEn, priceMonthly: p.priceMonthly, priceYearly: p.priceYearly, isPublic: p.isPublic, isActive: p.isActive };
    this.formError.set(null);
    this.done.set(false);
    this.editing.set(p);
  }

  close(): void {
    if (!this.saving()) this.editing.set(null);
  }

  save(): void {
    const p = this.editing();
    if (!p || this.saving()) return;
    const price = (v: number | string | null) => (v === null || v === '' ? null : Number(v));
    this.saving.set(true);
    this.formError.set(null);
    this.api.updatePlan(p.id, { ...this.form, priceMonthly: price(this.form.priceMonthly), priceYearly: price(this.form.priceYearly) }).subscribe({
      next: saved => {
        this.plans.update(list => list?.map(x => (x.id === saved.id ? saved : x)) ?? null);
        this.saving.set(false);
        this.editing.set(null);
        this.done.set(true);
      },
      error: e => { this.saving.set(false); this.formError.set(this.errors.message(e)); },
    });
  }
}
