import { CurrencyPipe, DecimalPipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, ParamMap, Params, Router, RouterLink } from '@angular/router';
import { BehaviorSubject, Subject, catchError, combineLatest, debounceTime, distinctUntilChanged, firstValueFrom, map, of, switchMap, tap } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { messageFrom } from '../../../core/services/error-message';
import { Pager } from '../../../shared/components/pager/pager';
import { InventoryApi } from '../inventory.api';
import { CategoryDto, MaterialDto } from '../inventory.models';
import { InventoryTabs } from '../inventory-tabs/inventory-tabs';

interface Query { page: number; search: string; categoryId: number | null; active: boolean; low: boolean; sort: string; }

const PAGE_SIZE = 20;

@Component({
  selector: 'app-materials-page',
  imports: [RouterLink, CurrencyPipe, DecimalPipe, Pager, InventoryTabs],
  templateUrl: './materials-page.html',
  styleUrl: './materials-page.scss',
})
export class MaterialsPage {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly api = inject(InventoryApi);
  private readonly auth = inject(AuthService);

  readonly pageSize = PAGE_SIZE;
  readonly base = computed(() => `/${(this.auth.panel() ?? 'Admin').toLowerCase()}`);
  readonly canCreate = computed(() => this.auth.hasPermission('inventory.master'));

  readonly query = signal<Query>({ page: 1, search: '', categoryId: null, active: true, low: false, sort: '' });
  readonly items = signal<MaterialDto[]>([]);
  readonly total = signal(0);
  readonly loaded = signal(false);
  readonly loading = signal(false);
  readonly error = signal('');
  readonly searchText = signal('');
  readonly categories = signal<CategoryDto[]>([]);

  readonly hasFilters = computed(() => {
    const q = this.query();
    return !!q.search || !!q.categoryId || !q.active || q.low;
  });

  readonly sortOptions = [
    { value: '', text: 'Name A to Z' },
    { value: 'name:desc', text: 'Name Z to A' },
    { value: 'code:asc', text: 'Code' },
    { value: 'category:asc', text: 'Category' },
  ];

  private readonly search$ = new Subject<string>();
  private readonly retry$ = new BehaviorSubject<number>(0);

  constructor() {
    void this.loadCategories();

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
          return this.api.materials({
            page: q.page, pageSize: PAGE_SIZE, search: q.search, categoryId: q.categoryId, isActive: q.active,
            lowStockOnly: q.low || undefined, sortBy, sortDir,
          }).pipe(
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
        if (res.page > pages) this.goPage(pages);
      });
  }

  private async loadCategories(): Promise<void> {
    try { this.categories.set(await firstValueFrom(this.api.categories(false))); } catch { /* the filter stays empty */ }
  }

  onSearch(e: Event): void {
    const value = (e.target as HTMLInputElement).value;
    this.searchText.set(value);
    this.search$.next(value);
  }
  onCategory(e: Event): void { this.navigate({ categoryId: (e.target as HTMLSelectElement).value || null, page: null }); }
  onActive(e: Event): void { this.navigate({ active: (e.target as HTMLSelectElement).value === 'false' ? 'false' : null, page: null }); }
  onLow(e: Event): void { this.navigate({ low: (e.target as HTMLInputElement).checked ? 'true' : null, page: null }); }
  onSort(e: Event): void { this.navigate({ sort: (e.target as HTMLSelectElement).value || null, page: null }); }
  goPage(page: number): void { this.navigate({ page }); }
  clearFilters(): void { this.navigate({ search: null, categoryId: null, active: null, low: null, page: null }); }
  retry(): void { this.retry$.next(this.retry$.value + 1); }

  private navigate(change: Params): void {
    void this.router.navigate([], { relativeTo: this.route, queryParams: change, queryParamsHandling: 'merge' });
  }

  private parse(p: ParamMap): Query {
    const page = Number(p.get('page'));
    const cat = Number(p.get('categoryId'));
    const sort = p.get('sort') ?? '';
    return {
      page: Number.isInteger(page) && page > 0 ? page : 1,
      search: (p.get('search') ?? '').trim().slice(0, 100),
      categoryId: Number.isInteger(cat) && cat > 0 ? cat : null,
      active: p.get('active') !== 'false',
      low: p.get('low') === 'true',
      sort: this.sortOptions.some((o) => o.value === sort) ? sort : '',
    };
  }
}