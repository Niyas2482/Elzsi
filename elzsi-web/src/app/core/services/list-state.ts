import { WritableSignal, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, ParamMap, Params, Router } from '@angular/router';
import { BehaviorSubject, Observable, Subject, catchError, combineLatest, debounceTime, distinctUntilChanged, map, of, switchMap, tap } from 'rxjs';
import { PagedResult } from '../models/common.models';
import { messageFrom } from './error-message';

export const intParam = (p: ParamMap, key: string): number | null => {
  const n = Number(p.get(key));
  return Number.isInteger(n) && n > 0 ? n : null;
};
export const textParam = (p: ParamMap, key: string): string => (p.get(key) ?? '').trim().slice(0, 100);

interface ListConfig<T, Q> {
  initial: Q;
  parse: (p: ParamMap) => Q;
  load: (q: Q) => Observable<PagedResult<T>>;
}

/** The address bar is the single source of truth: every change reloads the list. Create it in a field initializer. */
export class ListState<T, Q extends { page: number; search: string }> {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly search$ = new Subject<string>();
  private readonly retry$ = new BehaviorSubject<number>(0);

  readonly query: WritableSignal<Q>;
  readonly items = signal<T[]>([]);
  readonly total = signal(0);
  readonly loaded = signal(false);
  readonly loading = signal(false);
  readonly error = signal('');
  readonly searchText = signal('');

  constructor(cfg: ListConfig<T, Q>) {
    this.query = signal(cfg.initial);

    this.search$
      .pipe(debounceTime(300), map((s) => s.trim()), distinctUntilChanged(), takeUntilDestroyed())
      .subscribe((s) => this.navigate({ search: s || null, page: null }));

    combineLatest([this.route.queryParamMap, this.retry$])
      .pipe(
        map(([p]) => cfg.parse(p)),
        tap((q) => {
          this.query.set(q);
          this.loading.set(true);
          this.error.set('');
          if (this.searchText().trim() !== q.search) this.searchText.set(q.search);
        }),
        switchMap((q) =>
          cfg.load(q).pipe(
            catchError((e) => {
              this.error.set(messageFrom(e));
              return of(null);
            }),
          ),
        ),
        takeUntilDestroyed(),
      )
      .subscribe((res) => {
        this.loading.set(false);
        if (!res) return;
        this.items.set(res.items);
        this.total.set(res.totalCount);
        this.loaded.set(true);
        const pages = Math.max(1, Math.ceil(res.totalCount / res.pageSize));
        if (res.page > pages) this.goPage(pages);          // the address asked for a page that no longer exists
      });
  }

  onSearch(e: Event): void {
    const value = (e.target as HTMLInputElement).value;
    this.searchText.set(value);
    this.search$.next(value);
  }
  setFilter(key: string, e: Event): void {
    this.navigate({ [key]: (e.target as HTMLInputElement | HTMLSelectElement).value || null, page: null });
  }
  setFlag(key: string, e: Event): void {
    this.navigate({ [key]: (e.target as HTMLInputElement).checked ? 'true' : null, page: null });
  }
  clear(keys: string[]): void {
    const change: Params = { page: null };
    for (const k of keys) change[k] = null;
    this.navigate(change);
  }
  goPage(page: number): void { this.navigate({ page }); }
  retry(): void { this.retry$.next(this.retry$.value + 1); }

  navigate(change: Params): void {
    void this.router.navigate([], { relativeTo: this.route, queryParams: change, queryParamsHandling: 'merge' });
  }
}