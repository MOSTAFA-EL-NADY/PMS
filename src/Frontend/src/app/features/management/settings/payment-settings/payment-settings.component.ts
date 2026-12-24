import { LoadErrorComponent } from '../../../../shared/components/load-error/load-error.component';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective } from '@jsverse/transloco';
import { PosApi } from '../../../../core/api/pos.api';
import { ErrorMessageService } from '../../../../core/i18n/error-message.service';

/**
 * Settings → Payment methods: card and wallet on or off for the whole business. Cash is always on
 * (change and refunds need it); points are switched under Loyalty. The till, collecting a balance
 * and refunds offer only what is on, and the API refuses the rest (PAYMENT.METHOD_DISABLED).
 */
@Component({
  selector: 'app-payment-settings',
  standalone: true,
  imports: [LoadErrorComponent, FormsModule, TranslocoDirective],
  template: `
    <ng-container *transloco="let t">
      @if (loadError()) {
        <app-load-error [message]="loadError()" (retry)="load()" />
      } @else {
        <form class="settings-group" novalidate (ngSubmit)="save()">
          <fieldset class="methods" [disabled]="!loaded()">
            <legend class="visually-hidden">{{ t('settings.sections.payments') }}</legend>
            <label class="toggle-row is-locked">
              <input type="checkbox" checked disabled aria-describedby="pm-cash-hint">
              <span>
                <span class="toggle-title">{{ t('sales.payment.cash') }}</span>
                <span id="pm-cash-hint" class="td-muted hint">{{ t('settings.payments.cashHint') }}</span>
              </span>
            </label>
            <label class="toggle-row">
              <input type="checkbox" id="pm-card" name="cardEnabled" [(ngModel)]="cardEnabled" aria-describedby="pm-card-hint">
              <span>
                <span class="toggle-title">{{ t('sales.payment.card') }}</span>
                <span id="pm-card-hint" class="td-muted hint">{{ t('settings.payments.cardHint') }}</span>
              </span>
            </label>
            <label class="toggle-row">
              <input type="checkbox" id="pm-wallet" name="walletEnabled" [(ngModel)]="walletEnabled" aria-describedby="pm-wallet-hint">
              <span>
                <span class="toggle-title">{{ t('sales.payment.wallet') }}</span>
                <span id="pm-wallet-hint" class="td-muted hint">{{ t('settings.payments.walletHint') }}</span>
              </span>
            </label>
          </fieldset>
          <p class="td-muted hint">{{ t('settings.payments.pointsHint') }}</p>
          @if (error()) { <div class="error-msg" role="alert">{{ error() }}</div> }
          @if (saved()) { <div class="saved-msg" role="status">{{ t('settings.payments.saved') }}</div> }
          <div>
            <!-- Disabled until the current switches have loaded, so a save can't turn methods off by accident. -->
            <button type="submit" class="btn-primary" id="save-payment-methods" [disabled]="saving() || !loaded()">{{ saving() ? t('common.saving') : t('common.save') }}</button>
          </div>
        </form>
      }
    </ng-container>
  `,
  styles: [`
    .settings-group { display: flex; flex-direction: column; gap: 16px; max-inline-size: 480px; }
    .methods { display: flex; flex-direction: column; gap: 0; border: 1px solid var(--border-default); border-radius: var(--radius-sm); padding: 0; margin: 0; }
    .toggle-row { display: flex; align-items: flex-start; gap: 12px; padding: 14px 16px; cursor: pointer;
      & + .toggle-row { border-block-start: 1px solid var(--border-default); }
      input { margin-block-start: 3px; } }
    .is-locked { cursor: default; }
    .toggle-title { display: block; font-weight: 500; }
    .hint { display: block; font-size: 12px; margin: 4px 0 0; }
    .saved-msg { color: var(--color-success); font-size: 13px; }
  `],
})
export class PaymentSettingsComponent implements OnInit {
  private api = inject(PosApi);
  private errors = inject(ErrorMessageService);

  cardEnabled = true;
  walletEnabled = true;
  loaded = signal(false);
  loadError = signal<string | null>(null);
  saving = signal(false);
  saved = signal(false);
  error = signal<string | null>(null);

  ngOnInit(): void { this.load(); }

  load(): void {
    this.loadError.set(null);
    this.api.settings().subscribe({
      next: s => { this.apply(s); this.loaded.set(true); },
      error: e => this.loadError.set(this.errors.message(e)),
    });
  }

  save(): void {
    this.saved.set(false);
    this.error.set(null);
    this.saving.set(true);
    this.api.savePaymentMethods({ cardEnabled: this.cardEnabled, walletEnabled: this.walletEnabled }).subscribe({
      next: s => { this.saving.set(false); this.apply(s); this.saved.set(true); },
      error: e => { this.saving.set(false); this.error.set(this.errors.message(e)); },
    });
  }

  private apply(s: { cardEnabled?: boolean; walletEnabled?: boolean }): void {
    this.cardEnabled = s.cardEnabled !== false;
    this.walletEnabled = s.walletEnabled !== false;
  }
}
