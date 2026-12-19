import { Component, computed, inject, output } from '@angular/core';
import { TranslocoDirective } from '@jsverse/transloco';
import { ApiError, ApiRequestError } from '../../../core/api/api.service';
import { ErrorMessageService } from '../../../core/i18n/error-message.service';
import { ConnectivityService } from '../../../core/offline/connectivity.service';
import { OfflineSalesService } from '../../../core/offline/offline-sales.service';
import { DialogDirective } from '../../../shared/directives/dialog.directive';
import { LOCALE_PIPES } from '../../../shared/pipes/locale-format.pipes';
import { offlineOrder } from './offline-order';
import { TimeZoneService } from '../../../core/time/time-zone.service';

/**
 * Sales waiting on this device: pending ones, rejected ones with the server's reason (translated
 * now, in whatever language the user has) and a resend button, plus what synced this session.
 */
@Component({
  selector: 'app-offline-queue-dialog',
  standalone: true,
  imports: [TranslocoDirective, DialogDirective, ...LOCALE_PIPES],
  templateUrl: './offline-queue-dialog.component.html',
  styleUrl: './offline-queue-dialog.component.scss',
})
export class OfflineQueueDialogComponent {
  readonly offlineSales = inject(OfflineSalesService);
  readonly connectivity = inject(ConnectivityService);
  private errors = inject(ErrorMessageService);
  readonly zones = inject(TimeZoneService);

  readonly closed = output<void>();

  /** Queued sales with their totals. */
  readonly queue = computed(() => this.offlineSales.sales().map(sale => ({ sale, order: offlineOrder(sale) })));

  syncNow(): void {
    void this.offlineSales.syncNow();
  }

  retrySale(id: string): void {
    void this.offlineSales.retry(id);
  }

  rejectionText(error: ApiError): string {
    return this.errors.message(new ApiRequestError([error], 0));
  }

  offlineRef(id: string): string {
    return OfflineSalesService.reference(id);
  }
}
