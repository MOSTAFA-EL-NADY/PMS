import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiService } from '../api/api.service';
import { MySubscription, SupportInfo } from './subscription.models';

/** The shop's subscription (web edition: the desktop answers 404). */
@Injectable({ providedIn: 'root' })
export class SubscriptionApi {
  private api = inject(ApiService);

  mine(): Observable<MySubscription> {
    return this.api.get<MySubscription>('subscription');
  }

  /** PMS support's details; anonymous, for the sign-in page of a suspended shop. */
  support(): Observable<SupportInfo> {
    return this.api.get<SupportInfo>('public/support');
  }
}
