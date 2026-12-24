import { LoadErrorComponent } from '../../../../shared/components/load-error/load-error.component';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { PosApi } from '../../../../core/api/pos.api';
import { PRICING_LIMITS } from '../../../../core/config/app-constants';
import { ErrorMessageService } from '../../../../core/i18n/error-message.service';

/**
 * Settings → Discounts: the largest manual discount a cashier may give, in percent of what it is
 * taken off (decision 4, docs/rbac-plan.md). Managers and owners have no limit.
 */
@Component({
  selector: 'app-discount-settings',
  standalone: true,
  imports: [LoadErrorComponent, FormsModule, TranslocoDirective],
  template: `
    <ng-container *transloco="let t">
      @if (loadError()) {
        <app-load-error [message]="loadError()" (retry)="load()" />
      } @else {
        <form class="settings-group" novalidate (ngSubmit)="save()">
          <div class="form-group">
            <label class="form-label" for="max-manual-discount">{{ t('settings.discounts.maxManual') }}</label>
            <input id="max-manual-discount" name="maxManualDiscountPercent" class="form-input" type="number" dir="ltr"
                   min="0" [max]="maxPercent" step="0.01" [(ngModel)]="value" [disabled]="!loaded()" aria-describedby="max-manual-discount-hint">
            <div id="max-manual-discount-hint" class="td-muted field-hint">{{ t('settings.discounts.hint') }}</div>
          </div>
          @if (error()) { <div class="error-msg" role="alert">{{ error() }}</div> }
          @if (saved()) { <div class="saved-msg" role="status">{{ t('settings.discounts.saved') }}</div> }
          <div>
            <button type="submit" class="btn-primary" [disabled]="saving() || !loaded()">{{ saving() ? t('common.saving') : t('common.save') }}</button>
          </div>
        </form>
      }
    </ng-container>
  `,
  styles: [`
    .settings-group { display: flex; flex-direction: column; gap: 16px; max-inline-size: 480px; }
    .form-group { margin-block-end: 0; }
    .field-hint { display: block; font-size: 12px; margin-block-start: 4px; }
    .saved-msg { color: var(--color-success); font-size: 13px; }
  `],
})
export class DiscountSettingsComponent implements OnInit {
  private api = inject(PosApi);
  private errors = inject(ErrorMessageService);
  private transloco = inject(TranslocoService);

  readonly maxPercent = PRICING_LIMITS.maxPercent;

  value: number | null = null;
  loaded = signal(false);
  loadError = signal<string | null>(null);
  saving = signal(false);
  saved = signal(false);
  error = signal<string | null>(null);

  ngOnInit(): void { this.load(); }

  load(): void {
    this.loadError.set(null);
    this.api.settings().subscribe({
      next: s => { this.value = s.maxManualDiscountPercent; this.loaded.set(true); },
      error: e => this.loadError.set(this.errors.message(e)),
    });
  }

  save(): void {
    this.saved.set(false);
    this.error.set(null);
    const value = this.value as number | string | null;
    const percent = value === null || value === '' ? NaN : Number(value);
    // Above 0 and below 100, like every discount (the API checks again: DISCOUNT.LIMIT_INVALID).
    if (!(percent > 0 && percent < this.maxPercent)) {
      this.error.set(this.transloco.translate('errors.DISCOUNT.LIMIT_INVALID', { max: this.maxPercent }));
      return;
    }
    this.saving.set(true);
    this.api.saveSettings({ maxManualDiscountPercent: percent }).subscribe({
      next: s => { this.saving.set(false); this.value = s.maxManualDiscountPercent; this.saved.set(true); },
      error: e => { this.saving.set(false); this.error.set(this.errors.message(e)); },
    });
  }
}
