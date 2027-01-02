import { Component, computed, input, output } from '@angular/core';
import { TranslocoDirective } from '@jsverse/transloco';
import { AdminNumberPipe } from './admin-number.pipe';

/** Previous, "page x of y", next under a list; hidden when everything fits on one page. */
@Component({
  selector: 'admin-pager',
  imports: [TranslocoDirective, AdminNumberPipe],
  template: `
    <ng-container *transloco="let t">
      @if (pages() > 1) {
        <nav class="pager" [attr.aria-label]="t('pager.label')">
          <button type="button" class="btn-ghost btn-sm" (click)="pageChange.emit(page() - 1)" [disabled]="page() <= 1">
            <svg class="flip-rtl" width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true"><path d="M15 18l-6-6 6-6"/></svg>
            {{ t('pager.previous') }}
          </button>
          <span class="pager-text" data-testid="pager-text">{{ t('pager.pageOf', { page: (page() | adminNumber), pages: (pages() | adminNumber) }) }}</span>
          <button type="button" class="btn-ghost btn-sm" (click)="pageChange.emit(page() + 1)" [disabled]="page() >= pages()">
            {{ t('pager.next') }}
            <svg class="flip-rtl" width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true"><path d="M9 18l6-6-6-6"/></svg>
          </button>
        </nav>
      }
    </ng-container>`,
  styles: [`
    .pager { display: flex; align-items: center; justify-content: space-between; gap: 12px; padding: 12px 16px; border-block-start: 1px solid var(--border-default); }
    .pager-text { font-size: 12px; color: var(--text-muted); }`],
})
export class AdminPagerComponent {
  readonly page = input.required<number>();
  readonly total = input.required<number>();
  readonly pageSize = input.required<number>();
  readonly pageChange = output<number>();
  readonly pages = computed(() => Math.max(1, Math.ceil(this.total() / this.pageSize())));
}
