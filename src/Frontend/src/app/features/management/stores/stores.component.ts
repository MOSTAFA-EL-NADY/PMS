import { Component, OnInit, computed, signal, inject } from '@angular/core';
import { AppNumberPipe } from '../../../shared/pipes/locale-format.pipes';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { StoresApi } from '../../../core/api/organization.api';
import { SaveStoreRequest, Store } from '../../../core/models/inventory.models';
import { ErrorMessageService } from '../../../core/i18n/error-message.service';

interface StoreForm {
  id?: string;
  name: string;
  address: string;
  isWarehouse: boolean;
  isActive: boolean;
}

@Component({
  selector: 'app-stores',
  standalone: true,
  imports: [AppNumberPipe, FormsModule, TranslocoDirective],
  templateUrl: './stores.component.html',
  styleUrl: './stores.component.scss'
})
export class StoresComponent implements OnInit {
  private errors = inject(ErrorMessageService);
  private transloco = inject(TranslocoService);

  stores = signal<Store[]>([]);
  loading = signal(false);
  error = signal<string | null>(null);
  saving = signal(false);
  modalError = signal<string | null>(null);

  showModal = false;
  editing: StoreForm | null = null;

  readonly activeCount = computed(() => this.stores().filter(s => s.isActive).length);
  readonly warehouseCount = computed(() => this.stores().filter(s => s.isWarehouse && s.isActive).length);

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
  }

  openAdd() {
    this.editing = { name: '', address: '', isWarehouse: false, isActive: true };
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
    };
    this.modalError.set(null);
    this.showModal = true;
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
