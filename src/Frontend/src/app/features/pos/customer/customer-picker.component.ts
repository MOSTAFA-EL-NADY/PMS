import { AfterViewInit, Component, DestroyRef, ElementRef, HostListener, OnInit, ViewChild, inject, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective } from '@jsverse/transloco';
import { Observable, Subject, catchError, debounceTime, from, map, of, startWith, switchMap } from 'rxjs';
import { ApiRequestError } from '../../../core/api/api.service';
import { CustomersApi } from '../../../core/api/customers.api';
import { UI_TIMINGS } from '../../../core/config/app-constants';
import { ErrorMessageService } from '../../../core/i18n/error-message.service';
import { Customer, TIER_BADGE } from '../../../core/models/customer.models';
import { ConnectivityService } from '../../../core/offline/connectivity.service';
import { DialogDirective } from '../../../shared/directives/dialog.directive';
import { LOCALE_PIPES } from '../../../shared/pipes/locale-format.pipes';
import { CustomerFormComponent } from '../../customers/customer-form/customer-form.component';
import { CartCustomer, CartStore } from '../state/cart.store';
import { PosRecentCustomers, toDigits } from './pos-recent-customers.service';

/**
 * POS: find the customer the sale is for (name, phone or email), or add one on the spot. With the
 * server unreachable it searches the customers recently served on this till, and adding is off.
 */
@Component({
  selector: 'app-customer-picker',
  standalone: true,
  imports: [FormsModule, TranslocoDirective, CustomerFormComponent, DialogDirective, ...LOCALE_PIPES],
  templateUrl: './customer-picker.component.html',
  styleUrl: './customer-picker.component.scss',
})
export class CustomerPickerComponent implements OnInit, AfterViewInit {
  private api = inject(CustomersApi);
  private recent = inject(PosRecentCustomers);
  private errors = inject(ErrorMessageService);
  private destroyRef = inject(DestroyRef);
  readonly connectivity = inject(ConnectivityService);
  readonly cart = inject(CartStore);

  picked = output<CartCustomer>();
  closed = output<void>();

  @ViewChild('searchInput') private searchInput?: ElementRef<HTMLInputElement>;

  readonly tierBadge = TIER_BADGE;
  term = '';
  results = signal<CartCustomer[]>([]);
  loading = signal(false);
  error = signal<string | null>(null);
  /** Results come from the device (server unreachable). */
  offline = signal(false);
  adding = signal(false);

  private search$ = new Subject<void>();

  ngOnInit(): void {
    this.search$.pipe(
      debounceTime(UI_TIMINGS.posSearchDebounceMs),
      startWith(undefined),
      switchMap(() => this.find(this.term)),
      takeUntilDestroyed(this.destroyRef),
    ).subscribe(results => {
      this.loading.set(false);
      this.results.set(results);
    });
  }

  ngAfterViewInit(): void {
    setTimeout(() => this.searchInput?.nativeElement.focus());
  }

  onTermChange(): void { this.search$.next(); }

  /** Escape while adding a customer closes the add form (back to the search), not the picker. */
  @HostListener('document:keydown.escape', ['$event'])
  onEscape(event: Event): void {
    if (!this.adding() || event.defaultPrevented) return;
    event.preventDefault();
    this.adding.set(false);
  }

  pick(customer: CartCustomer): void {
    void this.recent.remember(customer);
    this.picked.emit(customer);
  }

  /** Prefill for a new customer: what was typed goes to the phone if it is a number, else the name. */
  get newName(): string { return this.looksLikePhone ? '' : this.term.trim(); }
  get newPhone(): string { return this.looksLikePhone ? this.term.trim() : ''; }
  private get looksLikePhone(): boolean {
    const text = this.term.trim();
    return !!text && toDigits(text).length > 0 && !/\p{L}/u.test(text);
  }

  added(customer: Customer): void {
    this.adding.set(false);
    this.pick(toCartCustomer(customer));
  }

  private find(term: string): Observable<CartCustomer[]> {
    this.loading.set(true);
    this.error.set(null);
    const offline = () => {
      this.offline.set(true);
      return from(this.recent.search(term));
    };
    if (!this.connectivity.online()) return offline();
    this.offline.set(false);
    return this.api.search(term.trim()).pipe(
      map(page => page.items.map(toCartCustomer)),
      catchError(e => {
        if (e instanceof ApiRequestError && e.status === 0) return offline();
        this.error.set(this.errors.message(e));
        return of([]);
      }));
  }
}

export function toCartCustomer(c: Customer): CartCustomer {
  return { id: c.id, name: c.name, phone: c.phone ?? null, loyaltyPoints: c.loyaltyPoints, tier: c.tier };
}
