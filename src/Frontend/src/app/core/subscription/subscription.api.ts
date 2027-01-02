import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiService } from '../api/api.service';
import { PagedResult } from '../models/catalog.models';
import { PAGE_SIZES } from '../config/app-constants';
import { MySubscription, PublicPlans, ReportSubscriptionPayment, SubscriptionPayment, SupportInfo } from './subscription.models';

/** The shop's subscription (web edition: the desktop answers 404). */
@Injectable({ providedIn: 'root' })
export class SubscriptionApi {
  private api = inject(ApiService);

  mine(): Observable<MySubscription> {
    return this.api.get<MySubscription>('subscription');
  }

  /** The payments the shop sent PMS, newest first (owner only). */
  payments(page: number, pageSize: number = PAGE_SIZES.subscriptionPayments): Observable<PagedResult<SubscriptionPayment>> {
    return this.api.get<PagedResult<SubscriptionPayment>>('subscription/payments', { page, pageSize });
  }

  /** "I paid": it waits until PMS confirms it. */
  reportPayment(body: ReportSubscriptionPayment): Observable<SubscriptionPayment> {
    return this.api.post<SubscriptionPayment>('subscription/payments', body);
  }

  /** The landing page's plans, prices and trial days; anonymous. The page reads the first page of plans (there are a few). */
  publicPlans(): Observable<PublicPlans> {
    return this.api.get<PublicPlans>('public/plans', { page: 1, pageSize: PAGE_SIZES.publicPlans });
  }

  /** PMS support's details; anonymous, for the sign-in page of a suspended shop. */
  support(): Observable<SupportInfo> {
    return this.api.get<SupportInfo>('public/support');
  }
}
