import { LoadErrorComponent } from '../../../shared/components/load-error/load-error.component';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { AuthService } from '../../../core/auth/auth.service';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { CustomersApi } from '../../../core/api/customers.api';
import { PosApi } from '../../../core/api/pos.api';
import { FIELD_LENGTHS, LOYALTY_LIMITS, PAGE_SIZES } from '../../../core/config/app-constants';
import { ErrorMessageService } from '../../../core/i18n/error-message.service';
import { LocaleFormatService } from '../../../core/i18n/locale-format.service';
import { Customer, LoyaltyTransaction, TIER_BADGE } from '../../../core/models/customer.models';
import { OrderStatusCode, SalesOrderSummary } from '../../../core/models/pos.models';
import { LOCALE_PIPES } from '../../../shared/pipes/locale-format.pipes';
import { initialsOf } from '../../../shared/utils/initials';
import { uuidv7 } from '../../../shared/utils/uuid';
import { DialogDirective } from '../../../shared/directives/dialog.directive';
import { ReportPagerComponent } from '../../reports/report-pager.component';
import { CustomerFormComponent } from '../customer-form/customer-form.component';
import { NumberStepperComponent } from '../../../shared/components/number-stepper/number-stepper.component';
import { TimeZoneService } from '../../../core/time/time-zone.service';

/** One customer: contact details, purchase history and the points ledger, with manual adjustments. */
@Component({
  selector: 'app-customer-detail',
  standalone: true,
  imports: [LoadErrorComponent, NumberStepperComponent, FormsModule, RouterLink, TranslocoDirective, CustomerFormComponent, DialogDirective, ReportPagerComponent, ...LOCALE_PIPES],
  templateUrl: './customer-detail.component.html',
  styleUrl: './customer-detail.component.scss'
})
export class CustomerDetailComponent implements OnInit {
  private api = inject(CustomersApi);
  readonly canAdjustPoints = inject(AuthService).can('loyalty.adjust');
  private posApi = inject(PosApi);
  private errors = inject(ErrorMessageService);
  readonly zones = inject(TimeZoneService);
  private transloco = inject(TranslocoService);
  private format = inject(LocaleFormatService);
  private route = inject(ActivatedRoute);

  readonly tierBadge = TIER_BADGE;
  readonly lengths = FIELD_LENGTHS;
  readonly maxAdjustment = LOYALTY_LIMITS.maxAdjustmentPoints;
  readonly initials = initialsOf;

  private id = '';
  customer = signal<Customer | null>(null);
  loading = signal(true);
  loadError = signal<string | null>(null);
  error = signal<string | null>(null);
  toggling = signal(false);
  editing = signal(false);

  orders = signal<SalesOrderSummary[]>([]);
  ordersTotal = signal(0);
  ordersPage = signal(1);
  ordersError = signal<string | null>(null);
  ordersLoading = signal(true);
  readonly ordersPages = computed(() => Math.max(1, Math.ceil(this.ordersTotal() / PAGE_SIZES.customerOrders)));

  ledger = signal<LoyaltyTransaction[]>([]);
  ledgerTotal = signal(0);
  ledgerPage = signal(1);
  ledgerError = signal<string | null>(null);
  ledgerLoading = signal(true);
  readonly ledgerPages = computed(() => Math.max(1, Math.ceil(this.ledgerTotal() / PAGE_SIZES.customerLedger)));

  /** The "Deactivate this customer?" confirmation is open. */
  confirmingDeactivate = signal(false);

  // ---- adjust points dialog ----
  adjusting = signal(false);
  adjustPoints: number | null = null;
  adjustNote = '';
  adjustSaving = signal(false);
  adjustError = signal<string | null>(null);
  private adjustId = uuidv7();

  ngOnInit(): void {
    this.id = this.route.snapshot.paramMap.get('id') ?? '';
    this.loadCustomer();
    this.loadOrders(1);
    this.loadLedger(1);
  }

  loadCustomer(): void {
    this.loadError.set(null);
    this.loading.set(true);
    this.api.get(this.id).subscribe({
      next: c => { this.customer.set(c); this.loading.set(false); },
      error: e => { this.loadError.set(this.errors.message(e)); this.loading.set(false); },
    });
  }

  loadOrders(page: number): void {
    if (page < 1) return;
    this.ordersError.set(null);
    this.ordersLoading.set(true);
    this.posApi.orders({ customerId: this.id, page, pageSize: PAGE_SIZES.customerOrders }).subscribe({
      next: r => { this.orders.set(r.items); this.ordersTotal.set(r.totalCount); this.ordersPage.set(r.page); this.ordersLoading.set(false); },
      error: e => { this.ordersError.set(this.errors.message(e)); this.ordersLoading.set(false); },
    });
  }

  loadLedger(page: number): void {
    if (page < 1) return;
    this.ledgerError.set(null);
    this.ledgerLoading.set(true);
    this.api.ledger(this.id, page).subscribe({
      next: r => { this.ledger.set(r.items); this.ledgerTotal.set(r.totalCount); this.ledgerPage.set(r.page); this.ledgerLoading.set(false); },
      error: e => { this.ledgerError.set(this.errors.message(e)); this.ledgerLoading.set(false); },
    });
  }

  /** Badge colour of a sale's status (same scheme as Sales history and the dashboard). */
  statusBadge(status: OrderStatusCode): string {
    switch (status) {
      case 'Voided': return 'badge-error';
      case 'Returned':
      case 'PartiallyReturned':
      case 'PendingSync': return 'badge-warning';
      default: return 'badge-success';
    }
  }

  saved(c: Customer): void {
    this.editing.set(false);
    this.customer.set(c);
  }

  /** Deactivating asks first (the customer drops out of the POS); activating doesn't. */
  toggleActive(): void {
    const c = this.customer();
    if (!c) return;
    if (c.isActive) { this.confirmingDeactivate.set(true); return; }
    this.setActive(c);
  }

  confirmDeactivate(): void {
    this.confirmingDeactivate.set(false);
    const c = this.customer();
    if (c) this.setActive(c);
  }

  private setActive(c: Customer): void {
    this.toggling.set(true);
    this.error.set(null);
    this.api.setActive(c.id, !c.isActive).subscribe({
      next: updated => { this.toggling.set(false); this.customer.set(updated); },
      error: e => { this.toggling.set(false); this.error.set(this.errors.message(e)); },
    });
  }

  openAdjust(): void {
    this.adjustPoints = null;
    this.adjustNote = '';
    this.adjustError.set(null);
    this.adjustId = uuidv7();
    this.adjusting.set(true);
  }

  closeAdjust(): void { this.adjusting.set(false); }

  saveAdjust(): void {
    const points = this.adjustPoints;
    if (points == null || !Number.isInteger(points) || points === 0) {
      this.adjustError.set(this.transloco.translate('errors.LOYALTY.ADJUSTMENT_ZERO'));
      return;
    }
    if (Math.abs(points) > this.maxAdjustment) {
      this.adjustError.set(this.transloco.translate('customers.adjust.tooLarge', { max: this.format.number(this.maxAdjustment) }));
      return;
    }
    if (!this.adjustNote.trim()) {
      this.adjustError.set(this.transloco.translate('customers.adjust.noteRequired'));
      return;
    }
    this.adjustSaving.set(true);
    this.adjustError.set(null);
    this.api.adjustPoints(this.id, { id: this.adjustId, points, note: this.adjustNote.trim() }).subscribe({
      next: () => {
        this.adjustSaving.set(false);
        this.adjusting.set(false);
        this.loadCustomer();
        this.loadLedger(1);
      },
      error: e => { this.adjustSaving.set(false); this.adjustError.set(this.errors.message(e)); },
    });
  }
}
