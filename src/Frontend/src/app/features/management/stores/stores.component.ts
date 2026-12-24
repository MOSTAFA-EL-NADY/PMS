import { LoadErrorComponent } from '../../../shared/components/load-error/load-error.component';
import { Component, OnInit, signal, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { StoresApi } from '../../../core/api/organization.api';
import { SaveStoreRequest, Store, StoreTotals } from '../../../core/models/inventory.models';
import { ErrorMessageService } from '../../../core/i18n/error-message.service';
import { AppNumberPipe } from '../../../shared/pipes/locale-format.pipes';
import { DialogDirective } from '../../../shared/directives/dialog.directive';
import { FIELD_LENGTHS } from '../../../core/config/app-constants';
import { TimeZoneService } from '../../../core/time/time-zone.service';
import { LocaleFormatService } from '../../../core/i18n/locale-format.service';
import { TimeZoneSelectComponent } from '../../../shared/components/time-zone-select/time-zone-select.component';

interface StoreForm {
  id?: string;
  name: string;
  address: string;
  isWarehouse: boolean;
  isActive: boolean;
  timeZone: string;
}

@Component({
  selector: 'app-stores',
  standalone: true,
  imports: [LoadErrorComponent, FormsModule, TranslocoDirective, AppNumberPipe, DialogDirective, TimeZoneSelectComponent],
  templateUrl: './stores.component.html',
  styleUrl: './stores.component.scss'
})
export class StoresComponent implements OnInit {
  private errors = inject(ErrorMessageService);
  private transloco = inject(TranslocoService);
  private zones = inject(TimeZoneService);
  private format = inject(LocaleFormatService);

  readonly lengths = FIELD_LENGTHS;

  stores = signal<Store[]>([]);
  loading = signal(false);
  error = signal<string | null>(null);
  saving = signal(false);
  modalError = signal<string | null>(null);

  showModal = false;
  editing: StoreForm | null = null;

  /** The cards above the table, counted by the server over every branch (null until they load). */
  totals = signal<StoreTotals | null>(null);

  constructor(private api: StoresApi) {}

  ngOnInit(): void {
    this.load();
  }

  load() {
    this.loading.set(true);
    this.error.set(null);
    this.api.list(true).subscribe({
      next: stores => { this.stores.set(stores); this.loading.set(false); },
      error: e => { this.error.set(this.errors.message(e)); this.loading.set(false); },
    });
    this.api.totals().subscribe({
      next: totals => this.totals.set(totals),
      error: () => this.totals.set(null),
    });
  }

  openAdd() {
    // A new branch starts in the business's main zone.
    this.editing = { name: '', address: '', isWarehouse: false, isActive: true, timeZone: this.zones.main() };
    this.modalError.set(null);
    this.showModal = true;
  }

  openEdit(store: Store) {
    this.editing = {
      id: store.id,
      name: store.name,
      address: store.address ?? '',
      isWarehouse: store.isWarehouse,
      isActive: store.isActive,
      timeZone: store.timeZone,
    };
    this.modalError.set(null);
    this.showModal = true;
  }

  /** A zone's label for the table (localized name, id and offset). */
  zoneLabel(zone: string): string {
    return this.format.timeZoneLabel(zone);
  }

  closeModal() { this.showModal = false; this.editing = null; }

  save() {
    if (!this.editing) return;
    const form = this.editing;
    if (!form.name.trim()) { this.modalError.set(this.transloco.translate('stores.nameRequired')); return; }

    const request: SaveStoreRequest = {
      name: form.name.trim(),
      address: form.address.trim() || undefined,
      isWarehouse: form.isWarehouse,
      isActive: form.isActive,
      timeZone: form.timeZone,
    };

    this.saving.set(true);
    this.modalError.set(null);
    const done = () => { this.saving.set(false); this.closeModal(); this.load(); };
    const fail = (e: any) => { this.saving.set(false); this.modalError.set(this.errors.message(e)); };

    if (form.id) {
      this.api.update(form.id, request).subscribe({ next: done, error: fail });
    } else {
      this.api.create(request).subscribe({ next: done, error: fail });
    }
  }
}
