import { Component, OnInit, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective } from '@jsverse/transloco';
import { ErrorMessageService } from '@pms/core/i18n/error-message.service';
import { ADMIN_PAGE_SIZE, MAX_ADMIN_NOTE } from '../../../core/admin-constants';
import { PagedResult, TenantNote } from '../../../core/tenant.models';
import { TenantsApiService } from '../../../core/tenants-api.service';
import { AdminDatePipe } from '../../../shared/admin-date.pipe';
import { AdminPagerComponent } from '../../../shared/admin-pager.component';

/** The admins' own notes on the shop (the shop never sees them), newest first. */
@Component({
  selector: 'admin-tenant-notes',
  imports: [TranslocoDirective, FormsModule, AdminDatePipe, AdminPagerComponent],
  template: `
    <ng-container *transloco="let t">
      <form class="card note-form" (ngSubmit)="add()" novalidate>
        <label class="form-label" for="new-note">{{ t('notes.new') }}</label>
        <textarea class="form-input note-input" id="new-note" name="text" [(ngModel)]="text" [attr.maxlength]="maxNote"
                  rows="3" dir="auto" [placeholder]="t('notes.placeholder')"></textarea>
        @if (empty()) { <div class="auth-error" role="alert">{{ t('notes.empty') }}</div> }
        @if (formError(); as message) { <div class="auth-error" role="alert">{{ message }}</div> }
        <div class="note-actions">
          <span class="note-hint">{{ t('notes.hint') }}</span>
          <button type="submit" class="btn-primary" [disabled]="saving()" data-testid="add-note">{{ saving() ? t('common.saving') : t('notes.add') }}</button>
        </div>
      </form>

      <section class="card notes-card">
        @if (error(); as message) {
          <div class="empty-state error" role="alert">
            <div>{{ message }}</div>
            <button type="button" class="btn-ghost retry" (click)="load()">{{ t('common.tryAgain') }}</button>
          </div>
        } @else if (result(); as r) {
          @if (r.items.length === 0) {
            <p class="empty-state">{{ t('notes.none') }}</p>
          } @else {
            <ul class="notes" data-testid="notes">
              @for (n of r.items; track n.id) {
                <li class="note">
                  <p class="note-text data">{{ n.text }}</p>
                  <p class="note-meta">{{ n.at | adminDate }} · <bdi>{{ n.adminName }}</bdi></p>
                </li>
              }
            </ul>
            <admin-pager [page]="r.page" [total]="r.totalCount" [pageSize]="pageSize" (pageChange)="page = $event; load()" />
          }
        } @else {
          <p class="empty-state" role="status">{{ t('common.loading') }}</p>
        }
      </section>
    </ng-container>`,
  styles: [`
    .note-form { padding: 18px 20px; margin-block-end: 16px; }
    .note-input { height: auto; padding-block: 10px; resize: vertical; margin-block: 8px 12px; }
    .note-actions { display: flex; align-items: center; justify-content: space-between; gap: 12px; flex-wrap: wrap; }
    .note-hint { font-size: 12px; color: var(--text-muted); }
    .notes-card { overflow: hidden; }
    .retry { margin-block-start: 8px; }
    .notes { list-style: none; padding: 4px 20px; }
    .note { padding-block: 14px; border-block-end: 1px solid var(--border-default); }
    .note:last-child { border-block-end: 0; }
    .note-text { font-size: 14px; line-height: 1.6; white-space: pre-line; }
    .note-meta { font-size: 12px; color: var(--text-muted); margin-block-start: 6px; }`],
})
export class TenantNotesComponent implements OnInit {
  private api = inject(TenantsApiService);
  private errors = inject(ErrorMessageService);

  readonly tenantId = input.required<string>();
  readonly pageSize = ADMIN_PAGE_SIZE;
  readonly maxNote = MAX_ADMIN_NOTE;
  readonly result = signal<PagedResult<TenantNote> | null>(null);
  readonly error = signal<string | null>(null);
  readonly formError = signal<string | null>(null);
  readonly saving = signal(false);
  /** Add was pressed with nothing written. */
  readonly empty = signal(false);
  text = '';
  page = 1;

  ngOnInit(): void { this.load(); }

  load(): void {
    this.error.set(null);
    this.api.notes(this.tenantId(), this.page).subscribe({
      next: r => this.result.set(r),
      error: e => this.error.set(this.errors.message(e)),
    });
  }

  add(): void {
    if (this.saving()) return;
    if (!this.text.trim()) { this.empty.set(true); return; }
    this.empty.set(false);
    this.saving.set(true);
    this.formError.set(null);
    this.api.addNote(this.tenantId(), this.text.trim()).subscribe({
      next: () => { this.text = ''; this.saving.set(false); this.page = 1; this.load(); },
      error: e => { this.formError.set(this.errors.message(e)); this.saving.set(false); },
    });
  }
}
