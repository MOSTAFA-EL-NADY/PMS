import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective } from '@jsverse/transloco';
import { ErrorMessageService } from '@pms/core/i18n/error-message.service';
import { MAX_EMAIL, MAX_PAYMENT_ACCOUNT, MAX_PAYMENT_ACCOUNT_NAME, MAX_PHONE, MAX_SUBSCRIPTION_DAYS } from '../../core/admin-constants';
import { PlatformSettings } from '../../core/tenant.models';
import { TenantsApiService } from '../../core/tenants-api.service';

/**
 * The platform's settings: how long a new shop's free trial lasts and how many days a shop keeps
 * working after its period ends, where shops send money (InstaPay, Vodafone Cash) and how they reach
 * PMS support. None of it is in the (public) repository.
 */
@Component({
  selector: 'admin-platform-settings',
  imports: [TranslocoDirective, FormsModule],
  template: `
    <ng-container *transloco="let t">
      <header class="list-head">
        <h1 class="page-title">{{ t('platformSettings.title') }}</h1>
        <p class="list-sub">{{ t('platformSettings.subtitle') }}</p>
      </header>
      @if (loadError(); as message) {
        <div class="empty-state error" role="alert">
          <div>{{ message }}</div>
          <button type="button" class="btn-ghost retry" (click)="load()">{{ t('common.tryAgain') }}</button>
        </div>
      } @else if (form) {
        <form class="card settings-card" (ngSubmit)="save()" novalidate>
          <fieldset>
            <legend class="group-title">{{ t('platformSettings.days') }}</legend>
            <div class="row">
              <div class="form-group">
                <label class="form-label" for="trial">{{ t('platformSettings.trialDays') }}</label>
                <input class="form-input" type="number" id="trial" name="trialDays" [(ngModel)]="form.trialDays" min="1" [attr.max]="maxDays" dir="ltr">
                <p class="hint">{{ t('platformSettings.trialHint') }}</p>
              </div>
              <div class="form-group">
                <label class="form-label" for="grace">{{ t('platformSettings.graceDays') }}</label>
                <input class="form-input" type="number" id="grace" name="graceDays" [(ngModel)]="form.graceDays" min="0" [attr.max]="maxDays" dir="ltr">
                <p class="hint">{{ t('platformSettings.graceHint') }}</p>
              </div>
            </div>
          </fieldset>
          <fieldset>
            <legend class="group-title">{{ t('platformSettings.payment') }}</legend>
            <div class="row">
              <div class="form-group">
                <label class="form-label" for="instapay">{{ t('platformSettings.instaPay') }}</label>
                <input class="form-input" id="instapay" name="instaPayAccount" [(ngModel)]="form.instaPayAccount" [attr.maxlength]="maxAccount" dir="ltr">
              </div>
              <div class="form-group">
                <label class="form-label" for="vodafone">{{ t('platformSettings.vodafoneCash') }}</label>
                <input class="form-input" id="vodafone" name="vodafoneCashNumber" [(ngModel)]="form.vodafoneCashNumber" [attr.maxlength]="maxPhone" dir="ltr" inputmode="tel">
              </div>
            </div>
            <div class="form-group">
              <label class="form-label" for="account-name">{{ t('platformSettings.accountName') }}</label>
              <input class="form-input" id="account-name" name="paymentAccountName" [(ngModel)]="form.paymentAccountName" [attr.maxlength]="maxAccountName" dir="auto">
            </div>
          </fieldset>
          <fieldset>
            <legend class="group-title">{{ t('platformSettings.support') }}</legend>
            <div class="row">
              <div class="form-group">
                <label class="form-label" for="phone">{{ t('platformSettings.supportPhone') }}</label>
                <input class="form-input" id="phone" name="supportPhone" [(ngModel)]="form.supportPhone" [attr.maxlength]="maxPhone" dir="ltr" inputmode="tel">
              </div>
              <div class="form-group">
                <label class="form-label" for="whatsapp">{{ t('platformSettings.supportWhatsApp') }}</label>
                <input class="form-input" id="whatsapp" name="supportWhatsApp" [(ngModel)]="form.supportWhatsApp" [attr.maxlength]="maxPhone" dir="ltr" inputmode="tel">
              </div>
            </div>
            <div class="form-group">
              <label class="form-label" for="support-email">{{ t('platformSettings.supportEmail') }}</label>
              <input class="form-input" type="email" id="support-email" name="supportEmail" [(ngModel)]="form.supportEmail" [attr.maxlength]="maxEmail" dir="ltr">
            </div>
          </fieldset>
          @if (error(); as message) { <div class="auth-error" role="alert">{{ message }}</div> }
          @if (saved()) { <div class="auth-success" role="status" data-testid="settings-saved">{{ t('platformSettings.saved') }}</div> }
          <div class="actions">
            <button type="submit" class="btn-primary" [disabled]="saving()" data-testid="save-settings">{{ saving() ? t('common.saving') : t('platformSettings.save') }}</button>
          </div>
        </form>
      } @else {
        <p class="empty-state" role="status">{{ t('common.loading') }}</p>
      }
    </ng-container>
  `,
  styles: [`
    .list-head { margin-block-end: 16px; }
    .list-sub { color: var(--text-secondary); margin: 4px 0 0; }
    .settings-card { padding: 24px; display: grid; gap: 20px; max-width: 760px; }
    fieldset { border: 0; padding: 0; margin: 0; }
    .group-title { font-size: 15px; font-weight: 600; margin-block-end: 12px; }
    .row { display: grid; grid-template-columns: repeat(auto-fit, minmax(220px, 1fr)); gap: 12px; }
    .hint { color: var(--text-secondary); font-size: 12px; margin: 4px 0 0; }
    .actions { display: flex; }
    .retry { margin-block-start: 8px; }
  `],
})
export class PlatformSettingsComponent {
  private api = inject(TenantsApiService);
  private errors = inject(ErrorMessageService);

  readonly maxDays = MAX_SUBSCRIPTION_DAYS;
  readonly maxPhone = MAX_PHONE;
  readonly maxEmail = MAX_EMAIL;
  readonly maxAccount = MAX_PAYMENT_ACCOUNT;
  readonly maxAccountName = MAX_PAYMENT_ACCOUNT_NAME;
  form: PlatformSettings | null = null;
  readonly loadError = signal<string | null>(null);
  readonly error = signal<string | null>(null);
  readonly saving = signal(false);
  readonly saved = signal(false);

  constructor() { this.load(); }

  load(): void {
    this.loadError.set(null);
    this.api.settings().subscribe({ next: s => (this.form = { ...s }), error: e => this.loadError.set(this.errors.message(e)) });
  }

  save(): void {
    if (!this.form || this.saving()) return;
    this.saving.set(true);
    this.error.set(null);
    this.saved.set(false);
    this.api.saveSettings({ ...this.form, trialDays: Number(this.form.trialDays), graceDays: Number(this.form.graceDays) }).subscribe({
      next: s => { this.form = { ...s }; this.saving.set(false); this.saved.set(true); },
      error: e => { this.saving.set(false); this.error.set(this.errors.message(e)); },
    });
  }
}
