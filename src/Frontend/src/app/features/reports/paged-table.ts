import { DestroyRef, computed, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Observable, Subject, catchError, of, switchMap } from 'rxjs';
import { PAGE_SIZES } from '../../core/config/app-constants';
import { ErrorMessageService } from '../../core/i18n/error-message.service';
import { PagedResult } from '../../core/models/catalog.models';

/**
 * One paged report table: loads a page with `fetch`, keeps the latest answer only (a newer
 * request cancels an older one) and holds items, page, total, loading and a translated error.
 */
export class PagedTable<T> {
  readonly items = signal<T[]>([]);
  readonly page = signal(1);
  readonly total = signal(0);
  readonly loading = signal(false);
  readonly error = signal<string | null>(null);
  /** True once a load answered — tells "nothing yet" from "nothing at all". */
  readonly loaded = signal(false);
  readonly pageCount = computed(() => Math.max(1, Math.ceil(this.total() / this.pageSize)));

  private request$ = new Subject<number>();

  constructor(
    fetch: (page: number) => Observable<PagedResult<T>>,
    errors: ErrorMessageService,
    destroyRef: DestroyRef,
    private pageSize: number = PAGE_SIZES.reports,
  ) {
    this.request$.pipe(
      switchMap(page => {
        this.loading.set(true);
        this.error.set(null);
        return fetch(page).pipe(catchError(e => { this.error.set(errors.message(e)); return of(null); }));
      }),
      takeUntilDestroyed(destroyRef),
    ).subscribe(result => {
      this.loading.set(false);
      if (!result) return;
      this.items.set(result.items);
      this.total.set(result.totalCount);
      this.page.set(result.page);
      this.loaded.set(true);
    });
  }

  load(page = 1): void {
    this.request$.next(page);
  }

  goTo(page: number): void {
    if (page >= 1 && page <= this.pageCount()) this.load(page);
  }

  clear(): void {
    this.items.set([]);
    this.total.set(0);
    this.loaded.set(false);
    this.error.set(null);
  }
}
