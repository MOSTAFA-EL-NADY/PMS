import { inject } from '@angular/core';
import { ActivatedRoute, ParamMap, Router } from '@angular/router';

/** What a list screen keeps in its address. Empty values (and page 1) are left out of it. */
export type ListUrlValues = Record<string, string | number | boolean | null | undefined>;

/**
 * A list screen's search, filters and page in the address, so going back to it (or reloading the
 * page) shows the same rows (UX-01). The screen reads them once when it opens and writes them each
 * time it loads; the entry in the browser's history is replaced, so Back still leaves the screen.
 */
export class ListUrl {
  private readonly params: ParamMap;

  constructor(private route: ActivatedRoute, private router: Router) {
    this.params = route.snapshot.queryParamMap;
  }

  text(name: string): string {
    return this.params.get(name) ?? '';
  }

  flag(name: string): boolean {
    return this.params.get(name) === 'true';
  }

  /** The value when it is one of `allowed`, else `fallback` (an address typed or changed by hand). */
  oneOf<T extends string, F>(name: string, allowed: readonly T[], fallback: F): T | F {
    const value = this.params.get(name) as T | null;
    return value !== null && allowed.includes(value) ? value : fallback;
  }

  /** A sort like "total" or "-total" when its column is one of `columns`, else none. */
  sort(columns: readonly string[]): string {
    const value = this.text('sort');
    return columns.includes(value.replace(/^-/, '')) ? value : '';
  }

  page(): number {
    const page = Number(this.params.get('page'));
    return Number.isInteger(page) && page > 0 ? page : 1;
  }

  write(values: ListUrlValues): void {
    // The user is already on the way to another screen: a new navigation would cancel theirs.
    if (this.router.getCurrentNavigation()) return;
    const queryParams = Object.fromEntries(Object.entries(values)
      .map(([name, value]) => [name, value === '' || value === false || (name === 'page' && value === 1) ? null : value ?? null]));
    this.router.navigate([], { relativeTo: this.route, queryParams, queryParamsHandling: 'merge', replaceUrl: true });
  }
}

/** Call it in a field initializer of a list screen. */
export function injectListUrl(): ListUrl {
  return new ListUrl(inject(ActivatedRoute), inject(Router));
}
