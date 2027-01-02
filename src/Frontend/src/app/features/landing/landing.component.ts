import { Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { TranslocoDirective } from '@jsverse/transloco';
import { catchError, of } from 'rxjs';
import { ErrorMessageService } from '../../core/i18n/error-message.service';
import { LanguageService } from '../../core/i18n/language.service';
import { SubscriptionApi } from '../../core/subscription/subscription.api';
import { PlanPrice, PublicPlans } from '../../core/subscription/subscription.models';
import { LanguageSwitcherComponent } from '../../shared/components/language-switcher/language-switcher.component';
import { LOCALE_PIPES } from '../../shared/pipes/locale-format.pipes';

type Cycle = 'monthly' | 'yearly';

/** What PMS does, grouped the way a shop owner thinks about their day. The words are in the translations. */
const FEATURE_GROUPS = [
  { key: 'selling', items: ['pos', 'offline', 'payments', 'returns', 'offers'] },
  { key: 'stock', items: ['branches', 'variants', 'labels', 'lowStock'] },
  { key: 'buying', items: ['suppliers', 'import', 'cost'] },
  { key: 'running', items: ['reports', 'customers', 'roles', 'languages', 'desktop'] },
] as const;

const FAQ = ['card', 'trialEnds', 'offline', 'data', 'pay'] as const;

/** The receipt in the hero: what a sale on PMS prints. Amounts in EGP, the platform's currency. */
const RECEIPT_LINES = [
  { key: 'shirt', qty: 2, price: 240 },
  { key: 'jeans', qty: 1, price: 650 },
  { key: 'socks', qty: 3, price: 45 },
] as const;

/**
 * The public landing page (web edition, signed out): what PMS does, the plan's monthly and yearly
 * price from the API (the saving is the server's), and a way in. The cycle picked here goes with the
 * sign-up (`/register?cycle=yearly`) and is kept on the trial.
 */
@Component({
  selector: 'app-landing',
  imports: [TranslocoDirective, RouterLink, LanguageSwitcherComponent, ...LOCALE_PIPES],
  templateUrl: './landing.component.html',
  styleUrl: './landing.component.scss',
})
export class LandingComponent {
  private api = inject(SubscriptionApi);
  private errors = inject(ErrorMessageService);
  private destroyRef = inject(DestroyRef);
  readonly language = inject(LanguageService);

  readonly groups = FEATURE_GROUPS;
  readonly faq = FAQ;
  readonly receipt = RECEIPT_LINES;
  readonly receiptTotal = RECEIPT_LINES.reduce((sum, l) => sum + l.qty * l.price, 0);
  /** The copyright year, as text (a year is never grouped like an amount). */
  readonly year = String(new Date().getFullYear());

  readonly offer = signal<PublicPlans | null>(null);
  readonly error = signal<string | null>(null);
  readonly cycle = signal<Cycle>('monthly');

  /** The plan on offer (the first public one). */
  readonly plan = computed<PlanPrice | null>(() => this.offer()?.plans.items[0] ?? null);
  readonly cycles = computed<Cycle[]>(() => {
    const p = this.plan();
    return [...(p?.priceMonthly != null ? ['monthly' as const] : []), ...(p?.priceYearly != null ? ['yearly' as const] : [])];
  });
  readonly price = computed(() => {
    const p = this.plan();
    return (this.cycle() === 'yearly' ? p?.priceYearly : p?.priceMonthly) ?? null;
  });

  constructor() {
    this.load();
  }

  load(): void {
    this.error.set(null);
    this.api.publicPlans().pipe(
      catchError(e => { this.error.set(this.errors.message(e)); return of(null); }),
      takeUntilDestroyed(this.destroyRef),
    ).subscribe(offer => {
      this.offer.set(offer);
      const cycles = this.cycles();
      if (cycles.length && !cycles.includes(this.cycle())) this.cycle.set(cycles[0]);
    });
  }

  planName(p: PlanPrice): string {
    return this.language.current() === 'ar' ? p.nameAr : p.nameEn;
  }
}
