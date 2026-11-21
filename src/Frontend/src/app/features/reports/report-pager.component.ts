import { Component, input, output } from '@angular/core';
import { TranslocoDirective } from '@jsverse/transloco';
import { LOCALE_PIPES } from '../../shared/pipes/locale-format.pipes';

/** Previous / "page x of y" / next under a report table; hidden when everything fits on one page. */
@Component({
  selector: 'app-report-pager',
  standalone: true,
  imports: [TranslocoDirective, ...LOCALE_PIPES],
  template: `
    <ng-container *transloco="let t">
      @if (pageCount() > 1) {
        <div class="pager">
          <button type="button" class="btn-ghost" (click)="pageChange.emit(page() - 1)" [disabled]="page() <= 1">
            <svg class="flip-rtl" width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true"><path d="M15 18l-6-6 6-6"/></svg>
            {{ t('sales.history.previous') }}
          </button>
          <span class="td-muted" data-testid="pager-text">{{ t('reports.pageOf', { page: (page() | appNumber), pages: (pageCount() | appNumber), total: (total() | appNumber) }) }}</span>
          <button type="button" class="btn-ghost" (click)="pageChange.emit(page() + 1)" [disabled]="page() >= pageCount()">
            {{ t('sales.history.next') }}
            <svg class="flip-rtl" width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true"><path d="M9 18l6-6-6-6"/></svg>
          </button>
        </div>
      }
    </ng-container>
  `,
  styles: [`
    .pager { display: flex; align-items: center; justify-content: space-between; gap: 12px; padding: 12px 24px; border-top: 1px solid var(--border-default); }
    .td-muted { color: var(--text-muted); font-size: 12px; }
    @media (max-width: 640px) { .pager { flex-wrap: wrap; justify-content: center; } }
  `],
})
export class ReportPagerComponent {
  page = input.required<number>();
  pageCount = input.required<number>();
  total = input.required<number>();
  pageChange = output<number>();
}
