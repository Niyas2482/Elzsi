import { DecimalPipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, ParamMap, Params, Router, RouterLink } from '@angular/router';
import { BehaviorSubject, Subject, catchError, combineLatest, debounceTime, distinctUntilChanged, firstValueFrom, map, of, switchMap, tap } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { messageFrom } from '../../../core/services/error-message';
import { Pager } from '../../../shared/components/pager/pager';
import { InventoryApi } from '../inventory.api';
import { LocationDto, LowStockDto, StockBalanceDto } from '../inventory.models';
import { InventoryTabs } from '../inventory-tabs/inventory-tabs';

interface Query { page: number; search: string; locationId: number | null; sort: string; }

const PAGE_SIZE = 20;

@Component({
  selector: 'app-stock-page',
  imports: [RouterLink, DecimalPipe, Pager, InventoryTabs],
  templateUrl: './stock-page.html',
  styleUrl: './stock-page.scss',
})
export class StockPage {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly api = inject(InventoryApi);
  private readonly auth = inject(AuthService);

  readonly pageSize = PAGE_SIZE;
  readonly base = computed(() => `/${(this.auth.panel() ?? 'Admin').toLowerCase()}`);
  readonly canMove = computed(() => this.auth.hasPermission('inventory.write'));
  readonly canCount = computed(() => this.auth.hasPermission('inventory.adjust'));

  readonly query = signal<Query>({ page: 1, search: '', locationId: null, sort: '' });
  readonly items = signal<StockBalanceDto[]>([]);
  readonly total = signal(0);
  readonly loaded = signal(false);
  readonly loading = signal(false);
  readonly error = signal('');
  readonly searchText = signal('');
  readonly locations = signal<LocationDto[]>([]);
  readonly low = signal<LowStockDto[]>([]);

  readonly hasFilters = computed(() => !!this.query().search || !!this.query().locationId);

  readonly sortOptions = [
    { value: '', text: 'Material A to Z' },
    { value: 'material:desc', text: 'Material Z to A' },
    { value: 'location:asc', text: 'Store A to Z' },
    { value: 'quantity:desc', text: 'Quantity, high to low' },
    { value: 'quantity:asc', text: 'Quantity, low to high' },
  ];

  private readonly search$ = new Subject<string>();
  private readonly retry$ = new BehaviorSubject<number>(0);

  constructor() {
    void this.loadSide();

    this.search$
      .pipe(debounceTime(300), map((s) => s.trim()), distinctUntilChanged(), takeUntilDestroyed())
      .subscribe((s) => this.navigate({ search: s || null, page: null }));

    combineLatest([this.route.queryParamMap, this.retry$])
      .pipe(
        map(([p]) => this.parse(p)),
        tap((q) => {
          this.query.set(q);
          this.loading.set(true);
          this.error.set('');
          if (this.searchText().trim() !== q.search) this.searchText.set(q.search);
        }),
        switchMap((q) => {
          const [sortBy, sortDir] = q.sort ? q.sort.split(':') : ['', ''];
          return this.api.balances({ page: q.page, pageSize: PAGE_SIZE, search: q.search, locationId: q.locationId, sortBy, sortDir }).pipe(
            catchError((e) => {
              this.error.set(messageFrom(e));
              return of(null);
            }),
          );
        }),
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

  // The store filter and the low-stock panel. A failure here must not break the page.
  private async loadSide(): Promise<void> {
    try { this.locations.set(await firstValueFrom(this.api.locations(false))); } catch { /* the filter stays empty */ }
    try { this.low.set(await firstValueFrom(this.api.lowStock())); } catch { /* no panel */ }
  }

  onSearch(e: Event): void {
    const value = (e.target as HTMLInputElement).value;
    this.searchText.set(value);
    this.search$.next(value);
  }
  onLocation(e: Event): void { this.navigate({ locationId: (e.target as HTMLSelectElement).value || null, page: null }); }
  onSort(e: Event): void { this.navigate({ sort: (e.target as HTMLSelectElement).value || null, page: null }); }
  goPage(page: number): void { this.navigate({ page }); }
  clearFilters(): void { this.navigate({ search: null, locationId: null, page: null }); }
  retry(): void { this.retry$.next(this.retry$.value + 1); }

  private navigate(change: Params): void {
    void this.router.navigate([], { relativeTo: this.route, queryParams: change, queryParamsHandling: 'merge' });
  }

  private parse(p: ParamMap): Query {
    const page = Number(p.get('page'));
    const loc = Number(p.get('locationId'));
    const sort = p.get('sort') ?? '';
    return {
      page: Number.isInteger(page) && page > 0 ? page : 1,
      search: (p.get('search') ?? '').trim().slice(0, 100),
      locationId: Number.isInteger(loc) && loc > 0 ? loc : null,
      sort: this.sortOptions.some((o) => o.value === sort) ? sort : '',
    };
  }
}