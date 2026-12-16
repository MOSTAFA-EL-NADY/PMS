import { Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { Subject, catchError, debounceTime, of, switchMap } from 'rxjs';
import { SuppliersApi } from '../../core/api/purchasing.api';
import { FIELD_LENGTHS, PAGE_SIZES, UI_TIMINGS } from '../../core/config/app-constants';
import { ErrorMessageService } from '../../core/i18n/error-message.service';
import { SaveSupplierRequest, Supplier } from '../../core/models/purchasing.models';
import { DialogDirective } from '../../shared/directives/dialog.directive';
import { LOCALE_PIPES } from '../../shared/pipes/locale-format.pipes';

type StatusFilter = 'all' | 'active' | 'inactive';

interface SupplierForm {
  id?: string;
  name: string;
  contactName: string;
  email: string;
  phone: string;
  address: string;
  notes: string;
}

/** Suppliers: who stock is bought from. Deactivated instead of deleted — their orders keep pointing at them. */
@Component({
  selector: 'app-suppliers',
  standalone: true,
  imports: [FormsModule, RouterLink, TranslocoDirective, DialogDirective, ...LOCALE_PIPES],
  templateUrl: './suppliers.component.html',
  styleUrl: './suppliers.component.scss'
})
export class SuppliersComponent implements OnInit {
  private api = inject(SuppliersApi);
  private errors = inject(ErrorMessageService);
  private transloco = inject(TranslocoService);
  private destroyRef = inject(DestroyRef);

  readonly lengths = FIELD_LENGTHS;
  readonly statuses: StatusFilter[] = ['all', 'active', 'inactive'];

  suppliers = signal<Supplier[]>([]);
  totalCount = signal(0);
  page = signal(1);
  loading = signal(false);
  error = signal<string | null>(null);

  search = '';
  status: StatusFilter = 'all';
  /** Only suppliers with money still to pay. */
  owedOnly = false;

  readonly pageCount = computed(() => Math.max(1, Math.ceil(this.totalCount() / PAGE_SIZES.suppliers)));

  // ---- add / edit ----
  editing: SupplierForm | null = null;
  saving = signal(false);
  modalError = signal<string | null>(null);
  /** The supplier whose active flag is being changed (its row button shows progress). */
  toggling = signal<string | null>(null);

  private load$ = new Subject<number>();

  ngOnInit(): void {
    this.load$.pipe(
      debounceTime(UI_TIMINGS.listReloadDebounceMs),
      switchMap(page => {
        this.loading.set(true);
        this.error.set(null);
        return this.api.list({
          search: this.search.trim() || undefined,
          isActive: this.status === 'all' ? undefined : this.status === 'active',
          owedOnly: this.owedOnly || undefined,
          page,
        }).pipe(catchError(e => { this.error.set(this.errors.message(e)); return of(null); }));
      }),
      takeUntilDestroyed(this.destroyRef),
    ).subscribe(result => {
      this.loading.set(false);
      if (!result) return;
      this.suppliers.set(result.items);
      this.totalCount.set(result.totalCount);
      this.page.set(result.page);
    });
    this.reload();
  }

  reload(): void { this.load$.next(1); }

  setStatus(status: StatusFilter): void {
    this.status = status;
    this.reload();
  }

  goToPage(page: number): void {
    if (page < 1 || page > this.pageCount()) return;
    this.load$.next(page);
  }

  openAdd(): void {
    this.editing = { name: '', contactName: '', email: '', phone: '', address: '', notes: '' };
    this.modalError.set(null);
  }

  openEdit(s: Supplier): void {
    this.editing = {
      id: s.id, name: s.name, contactName: s.contactName ?? '', email: s.email ?? '',
      phone: s.phone ?? '', address: s.address ?? '', notes: s.notes ?? '',
    };
    this.modalError.set(null);
  }

  closeModal(): void { this.editing = null; }

  save(): void {
    const form = this.editing;
    if (!form) return;
    if (!form.name.trim()) { this.modalError.set(this.transloco.translate('suppliers.form.nameRequired')); return; }

    const opt = (v: string) => v.trim() || undefined;
    const request: SaveSupplierRequest = {
      name: form.name.trim(), contactName: opt(form.contactName), email: opt(form.email),
      phone: opt(form.phone), address: opt(form.address), notes: opt(form.notes),
    };
    this.saving.set(true);
    this.modalError.set(null);
    const call = form.id ? this.api.update(form.id, request) : this.api.create(request);
    call.subscribe({
      next: () => { this.saving.set(false); this.closeModal(); this.load$.next(this.page()); },
      error: e => { this.saving.set(false); this.modalError.set(this.errors.message(e)); },
    });
  }

  toggleActive(s: Supplier): void {
    this.toggling.set(s.id);
    this.error.set(null);
    this.api.setActive(s.id, !s.isActive).subscribe({
      next: updated => {
        this.toggling.set(null);
        this.suppliers.update(list => list.map(x => x.id === updated.id ? updated : x));
      },
      error: e => { this.toggling.set(null); this.error.set(this.errors.message(e)); },
    });
  }
}
