import { Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, ParamMap, Params, Router, RouterLink } from '@angular/router';
import { BehaviorSubject, Subject, catchError, combineLatest, debounceTime, distinctUntilChanged, map, of, switchMap, tap } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { messageFrom } from '../../../core/services/error-message';
import { Pager } from '../../../shared/components/pager/pager';
import { SubcontractorDto } from '../subcontractor.models';
import { SubcontractorsApi } from '../subcontractors.api';

interface Query { page: number; search: string; active: boolean; sort: string; }

const PAGE_SIZE = 20;

@Component({
  selector: 'app-subcontractors-page',
  imports: [RouterLink, Pager],
  templateUrl: './subcontractors-page.html',
  styleUrl: './subcontractors-page.scss',
})
export class SubcontractorsPage {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly api = inject(SubcontractorsApi);
  private readonly auth = inject(AuthService);

  readonly pageSize = PAGE_SIZE;
  readonly base = computed(() => `/${(this.auth.panel() ?? 'Admin').toLowerCase()}`);
  readonly canCreate = computed(() => this.auth.hasPermission('subcontractors.write'));

  readonly query = signal<Query>({ page: 1, search: '', active: true, sort: '' });
  readonly items = signal<SubcontractorDto[]>([]);
  readonly total = signal(0);
  readonly loaded = signal(false);
  readonly loading = signal(false);
  readonly error = signal('');
  readonly searchText = signal('');

  readonly hasFilters = computed(() => !!this.query().search || !this.query().active);

  readonly sortOptions = [
    { value: '', text: 'Name A to Z' },
    { value: 'name:desc', text: 'Name Z to A' },
    { value: 'createdat:desc', text: 'Newest first' },
  ];

  private readonly search$ = new Subject<string>();
  private readonly retry$ = new BehaviorSubject<number>(0);

  constructor() {
    // Typing in the search box: wait 300 ms, then put it in the URL.
    this.search$
      .pipe(debounceTime(300), map((s) => s.trim()), distinctUntilChanged(), takeUntilDestroyed())
      .subscribe((s) => this.navigate({ search: s || null, page: null }));

    // The URL is the single source of truth: every change reloads the list.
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
          return this.api.list({ page: q.page, pageSize: PAGE_SIZE, search: q.search, isActive: q.active, sortBy, sortDir }).pipe(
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
        if (res.page > pages) this.goPage(pages);          // the URL asked for a page that no longer exists
      });
  }

  onSearch(e: Event): void {
    const value = (e.target as HTMLInputElement).value;
    this.searchText.set(value);
    this.search$.next(value);
  }
  onActive(e: Event): void { this.navigate({ active: (e.target as HTMLSelectElement).value === 'false' ? 'false' : null, page: null }); }
  onSort(e: Event): void { this.navigate({ sort: (e.target as HTMLSelectElement).value || null, page: null }); }
  goPage(page: number): void { this.navigate({ page }); }
  clearFilters(): void { this.navigate({ search: null, active: null, page: null }); }
  retry(): void { this.retry$.next(this.retry$.value + 1); }

  private navigate(change: Params): void {
    void this.router.navigate([], { relativeTo: this.route, queryParams: change, queryParamsHandling: 'merge' });
  }

  private parse(p: ParamMap): Query {
    const page = Number(p.get('page'));
    const sort = p.get('sort') ?? '';
    return {
      page: Number.isInteger(page) && page > 0 ? page : 1,
      search: (p.get('search') ?? '').trim().slice(0, 100),
      active: p.get('active') !== 'false',
      sort: this.sortOptions.some((o) => o.value === sort) ? sort : '',
    };
  }
}