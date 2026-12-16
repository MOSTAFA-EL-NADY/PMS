import { Component, OnInit, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { CustomersApi } from '../../../core/api/customers.api';
import { FIELD_LENGTHS } from '../../../core/config/app-constants';
import { ErrorMessageService } from '../../../core/i18n/error-message.service';
import { Customer, SaveCustomerRequest } from '../../../core/models/customer.models';
import { DialogDirective } from '../../../shared/directives/dialog.directive';
import { DirtyGuard, UnsavedHintComponent } from '../../../shared/utils/dirty-guard';
import { uuidv7 } from '../../../shared/utils/uuid';

/**
 * Add / edit customer dialog. Used by the customers screen, the customer page and the POS
 * quick-add. A new customer gets its id here, so a retried save can't create a duplicate.
 */
@Component({
  selector: 'app-customer-form',
  standalone: true,
  imports: [FormsModule, TranslocoDirective, DialogDirective, UnsavedHintComponent],
  templateUrl: './customer-form.component.html',
  styleUrl: './customer-form.component.scss',
})
export class CustomerFormComponent implements OnInit {
  private api = inject(CustomersApi);
  private errors = inject(ErrorMessageService);
  private transloco = inject(TranslocoService);

  /** The customer to edit; `null` adds a new one. */
  customer = input<Customer | null>(null);
  /** Prefill for a new customer (the POS passes what the cashier searched for). */
  initialName = input('');
  initialPhone = input('');

  saved = output<Customer>();
  closed = output<void>();

  readonly lengths = FIELD_LENGTHS;

  name = '';
  phone = '';
  email = '';
  notes = '';
  saving = signal(false);
  error = signal<string | null>(null);
  /** Which field the client-side error is about (marks it aria-invalid); null for server errors. */
  errorField = signal<'name' | 'contact' | null>(null);
  private newId = uuidv7();
  /** Keeps the dialog open on an outside click / Escape once something was typed. */
  readonly guard = new DirtyGuard(() => [this.name, this.phone, this.email, this.notes]);

  ngOnInit(): void {
    const c = this.customer();
    this.name = c?.name ?? this.initialName();
    this.phone = c?.phone ?? this.initialPhone();
    this.email = c?.email ?? '';
    this.notes = c?.notes ?? '';
    this.guard.mark();
  }

  /** Backdrop click or Escape: closes unless there are unsaved changes. */
  dismiss(): void { this.guard.dismiss(() => this.closed.emit()); }

  save(): void {
    this.errorField.set(null);
    if (!this.name.trim()) {
      this.errorField.set('name');
      this.error.set(this.transloco.translate('customers.form.nameRequired'));
      return;
    }
    if (!this.phone.trim() && !this.email.trim()) {
      this.errorField.set('contact');
      this.error.set(this.transloco.translate('errors.CUSTOMER.CONTACT_REQUIRED'));
      return;
    }
    const opt = (v: string) => v.trim() || undefined;
    const request: SaveCustomerRequest = {
      name: this.name.trim(), phone: opt(this.phone), email: opt(this.email), notes: opt(this.notes),
    };
    const existing = this.customer();
    this.saving.set(true);
    this.error.set(null);
    const call = existing ? this.api.update(existing.id, request) : this.api.create({ ...request, id: this.newId });
    call.subscribe({
      next: c => { this.saving.set(false); this.saved.emit(c); },
      error: e => { this.saving.set(false); this.error.set(this.errors.message(e)); },
    });
  }
}
