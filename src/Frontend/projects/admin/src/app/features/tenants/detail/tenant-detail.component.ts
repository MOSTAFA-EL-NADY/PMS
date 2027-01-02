import { Component, OnInit, computed, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { TranslocoDirective } from '@jsverse/transloco';
import { ErrorMessageService } from '@pms/core/i18n/error-message.service';
import { DialogDirective } from '@pms/shared/directives/dialog.directive';
import { MAX_ADMIN_NOTE } from '../../../core/admin-constants';
import { SUSPEND_REASONS, SuspendReason, TenantDetail } from '../../../core/tenant.models';
import { TenantsApiService } from '../../../core/tenants-api.service';
import { AdminDatePipe } from '../../../shared/admin-date.pipe';
import { AdminNumberPipe } from '../../../shared/admin-number.pipe';
import { TenantNotesComponent } from './tenant-notes.component';
import { TenantTimelineComponent } from './tenant-timeline.component';
import { TenantUsersComponent } from './tenant-users.component';
import { TenantSubscriptionComponent } from './tenant-subscription.component';
import { TenantPaymentsComponent } from './tenant-payments.component';
import { TenantStatsComponent } from './tenant-stats.component';

export const TENANT_TABS = ['overview', 'subscription', 'payments', 'users', 'timeline', 'notes'] as const;
export type TenantTab = typeof TENANT_TABS[number];

/**
 * One shop: its details and figures, and tabs for its users, its timeline and the admins' notes.
 * Suspending it asks for a reason first; the tab shown lives in the address.
 */
@Component({
  selector: 'admin-tenant-detail',
  imports: [TranslocoDirective, RouterLink, FormsModule, DialogDirective, AdminDatePipe, AdminNumberPipe,
    TenantUsersComponent, TenantTimelineComponent, TenantNotesComponent, TenantSubscriptionComponent, TenantPaymentsComponent, TenantStatsComponent],
  templateUrl: './tenant-detail.component.html',
  styleUrl: './tenant-detail.component.scss',
})
export class TenantDetailComponent implements OnInit {
  private api = inject(TenantsApiService);
  private errors = inject(ErrorMessageService);
  private route = inject(ActivatedRoute);
  private router = inject(Router);

  /** The shop's id, from the route. */
  readonly id = input.required<string>();

  readonly tabs = TENANT_TABS;
  readonly reasons = SUSPEND_REASONS;
  readonly maxNote = MAX_ADMIN_NOTE;
  readonly tenant = signal<TenantDetail | null>(null);
  readonly loadError = signal<string | null>(null);
  readonly tab = signal<TenantTab>(this.tabFromUrl());
  /** Bumped after a change, so the timeline reloads. */
  readonly changes = signal(0);

  readonly dialog = signal<'suspend' | 'resume' | null>(null);
  reason: SuspendReason | null = null;
  note = '';
  readonly saving = signal(false);
  readonly dialogError = signal<string | null>(null);
  readonly missingReason = signal(false);

  readonly suspended = computed(() => this.tenant()?.state === 'suspended');

  ngOnInit(): void { this.load(); }

  load(): void {
    this.loadError.set(null);
    this.api.get(this.id()).subscribe({
      next: t => this.tenant.set(t),
      error: e => this.loadError.set(this.errors.message(e)),
    });
  }

  select(tab: TenantTab): void {
    this.tab.set(tab);
    void this.router.navigate([], { relativeTo: this.route, replaceUrl: true, queryParams: { tab: tab === 'overview' ? null : tab } });
  }

  /** Arrow keys move between tabs (the tab list's keyboard pattern). */
  onTabKey(event: KeyboardEvent, index: number): void {
    const rtl = document.documentElement.dir === 'rtl';
    const step = event.key === 'ArrowRight' ? (rtl ? -1 : 1) : event.key === 'ArrowLeft' ? (rtl ? 1 : -1) : 0;
    if (!step) return;
    event.preventDefault();
    const next = this.tabs[(index + step + this.tabs.length) % this.tabs.length];
    this.select(next);
    setTimeout(() => document.getElementById(`tab-${next}`)?.focus());
  }

  /** A user was turned off or on: the figures and the timeline are out of date. */
  onUsersChanged(): void {
    this.changes.update(n => n + 1);
    this.load();
  }

  /** The subscription changed: show the shop as the server now has it, and reload its timeline. */
  onSubscriptionChanged(t: TenantDetail): void {
    this.tenant.set(t);
    this.changes.update(n => n + 1);
  }

  /** A payment was decided or recorded: the subscription and the timeline changed. */
  onPaymentsChanged(): void {
    this.changes.update(n => n + 1);
    this.load();
  }

  open(kind: 'suspend' | 'resume'): void {
    this.reason = null;
    this.note = '';
    this.dialogError.set(null);
    this.missingReason.set(false);
    this.dialog.set(kind);
  }

  close(): void {
    if (!this.saving()) this.dialog.set(null);
  }

  confirm(): void {
    const kind = this.dialog();
    if (!kind || this.saving()) return;
    if (kind === 'suspend' && !this.reason) { this.missingReason.set(true); return; }
    this.saving.set(true);
    this.dialogError.set(null);
    const call = kind === 'suspend' ? this.api.suspend(this.id(), this.reason!, this.note) : this.api.resume(this.id(), this.note);
    call.subscribe({
      next: t => {
        this.tenant.set(t);
        this.saving.set(false);
        this.dialog.set(null);
        this.changes.update(n => n + 1);
      },
      error: e => { this.dialogError.set(this.errors.message(e)); this.saving.set(false); },
    });
  }

  private tabFromUrl(): TenantTab {
    const tab = this.route.snapshot.queryParamMap.get('tab');
    return TENANT_TABS.includes(tab as TenantTab) ? tab as TenantTab : 'overview';
  }
}
