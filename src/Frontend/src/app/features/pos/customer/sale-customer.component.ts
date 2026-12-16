import { Component, inject, output } from '@angular/core';
import { TranslocoDirective } from '@jsverse/transloco';
import { LOCALE_PIPES } from '../../../shared/pipes/locale-format.pipes';
import { CartStore } from '../state/cart.store';

/** The sale's customer, under the cart header: who earns the points, or a button to add one. */
@Component({
  selector: 'app-sale-customer',
  standalone: true,
  imports: [TranslocoDirective, ...LOCALE_PIPES],
  templateUrl: './sale-customer.component.html',
  styleUrl: './sale-customer.component.scss',
})
export class SaleCustomerComponent {
  readonly cart = inject(CartStore);
  /** Open the customer picker. */
  pick = output<void>();
}
