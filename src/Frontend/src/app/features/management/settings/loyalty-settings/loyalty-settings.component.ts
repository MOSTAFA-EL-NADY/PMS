import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { LoyaltySettingsApi } from '../../../../core/api/customers.api';
import { LOYALTY_LIMITS, MONEY_SCALE } from '../../../../core/config/app-constants';
import { ErrorMessageService } from '../../../../core/i18n/error-message.service';
import { LoyaltySettings } from '../../../../core/models/customer.models';
import { LOCALE_PIPES } from '../../../../shared/pipes/locale-format.pipes';

/** Settings → Loyalty: whether sales earn points, how many, and where each tier starts. */
@Component({
  selector: 'app-loyalty-settings',
  standalone: true,
  imports: [FormsModule, TranslocoDirective, ...LOCALE_PIPES],
  templateUrl: './loyalty-settings.component.html',
  styleUrl: './loyalty-settings.component.scss',
})
export class LoyaltySettingsComponent implements OnInit {
  private api = inject(LoyaltySettingsApi);
  private errors = inject(ErrorMessageService);
  private transloco = inject(TranslocoService);

  readonly limits = LOYALTY_LIMITS;
  readonly amountStep = 1 / 10 ** MONEY_SCALE;

  form = signal<LoyaltySettings | null>(null);
  loadError = signal<string | null>(null);
  saving = signal(false);
  saved = signal(false);
  error = signal<string | null>(null);

  ngOnInit(): void {
    this.api.get().subscribe({
      next: s => this.form.set({ ...s }),
      error: e => this.loadError.set(this.errors.message(e)),
    });
  }

  save(): void {
    const f = this.form();
    if (!f) return;
    this.saved.set(false);
    const amount = Number(f.amountPerPoint);
    if (!(amount > 0) || amount > this.limits.maxAmountPerPoint) {
      this.error.set(this.transloco.translate('errors.LOYALTY.AMOUNT_PER_POINT_INVALID', { max: this.limits.maxAmountPerPoint }));
      return;
    }
    const [silver, gold, platinum] = [f.silverThreshold, f.goldThreshold, f.platinumThreshold].map(Number);
    if (![silver, gold, platinum].every(Number.isInteger) || !(silver > 0 && silver < gold && gold < platinum && platinum <= this.limits.maxTierThreshold)) {
      this.error.set(this.transloco.translate('errors.LOYALTY.THRESHOLDS_ORDER', { max: this.limits.maxTierThreshold }));
      return;
    }
    this.saving.set(true);
    this.error.set(null);
    this.api.update({ isEnabled: f.isEnabled, amountPerPoint: amount, silverThreshold: silver, goldThreshold: gold, platinumThreshold: platinum }).subscribe({
      next: s => { this.saving.set(false); this.form.set({ ...s }); this.saved.set(true); },
      error: e => { this.saving.set(false); this.error.set(this.errors.message(e)); },
    });
  }
}
