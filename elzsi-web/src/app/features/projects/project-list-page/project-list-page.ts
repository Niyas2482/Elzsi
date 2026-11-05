import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, ParamMap, Params, Router, RouterLink } from '@angular/router';
import { BehaviorSubject, Subject, catchError, combineLatest, debounceTime, distinctUntilChanged, map, of, switchMap, tap } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { messageFrom } from '../../../core/services/error-message';
import { Pager } from '../../../shared/components/pager/pager';
import { PAGE_SIZES, PROJECT_STATUSES, SORT_KEYS, STATUS_LABEL } from '../project.constants';
import { ProjectListState } from '../project-list-state';
import { ProjectDto, ProjectListQuery, ProjectStatus } from '../project.models';
import { StatusBadge } from '../project-status-badge/project-status-badge';
import { ProjectsApi } from '../projects.api';

const DEFAULT_QUERY: ProjectListQuery = { page: 1, pageSize: 20, search: '', status: '', sortBy: '', sortDir: 'asc' };

@Component({
  selector: 'app-project-list-page',
  imports: [RouterLink, DatePipe, CurrencyPipe, Pager, StatusBadge],
  templateUrl: './project-list-page.html',
  styleUrl: './project-list-page.scss',
})
export class ProjectListPage {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly api = inject(ProjectsApi);
  private readonly auth = inject(AuthService);
  private readonly listState = inject(ProjectListState);

  readonly statuses = PROJECT_STATUSES;
  readonly pageSizes = PAGE_SIZES;
  readonly label = (s: ProjectStatus) => STATUS_LABEL[s];

  readonly base = computed(() => `/${(this.auth.panel() ?? 'Admin').toLowerCase()}`);
  readonly canCreate = computed(() => this.auth.hasPermission('projects.write'));

  readonly query = signal<ProjectListQuery>(DEFAULT_QUERY);
  readonly items = signal<ProjectDto[]>([]);
  readonly total = signal(0);
  readonly loaded = signal(false);
  readonly loading = signal(false);
  readonly error = signal('');
  readonly searchText = signal('');
  readonly hasFilters = computed(() => !!this.query().search || !!this.query().status);
  readonly sortValue = computed(() => (this.query().sortBy ? `${this.query().sortBy}:${this.query().sortDir}` : ''));

  // Options for the phone-friendly sort dropdown (desktop sorts by clicking the column headers).
  readonly sortOptions = [
    { value: '', text: 'Newest first' },
    { value: 'name:asc', text: 'Name A to Z' },
    { value: 'name:desc', text: 'Name Z to A' },
    { value: 'code:asc', text: 'Code A to Z' },
    { value: 'startdate:asc', text: 'Start date, earliest' },
    { value: 'startdate:desc', text: 'Start date, latest' },
    { value: 'budget:desc', text: 'Budget, high to low' },
    { value: 'budget:asc', text: 'Budget, low to high' },
    { value: 'status:asc', text: 'Status' },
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
          this.listState.params = this.toParams(q);
          if (this.searchText().trim() !== q.search) this.searchText.set(q.search);
        }),
        switchMap((q) =>
          this.api.list(q).pipe(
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

        // If the URL asked for a page that no longer exists, jump to the last one.
        const pages = Math.max(1, Math.ceil(res.totalCount / res.pageSize));
        if (res.page > pages) this.goPage(pages);
      });
  }

  // ---- actions ----
  onSearch(e: Event): void {
    const value = (e.target as HTMLInputElement).value;
    this.searchText.set(value);
    this.search$.next(value);
  }
  onStatus(e: Event): void { this.navigate({ status: (e.target as HTMLSelectElement).value || null, page: null }); }
  onPageSize(e: Event): void { this.navigate({ pageSize: Number((e.target as HTMLSelectElement).value), page: null }); }
  onSortSelect(e: Event): void {
    const [key, dir] = (e.target as HTMLSelectElement).value.split(':');
    this.navigate(key ? { sortBy: key, sortDir: dir, page: null } : { sortBy: null, sortDir: null, page: null });
  }
  goPage(page: number): void { this.navigate({ page }); }
  clearFilters(): void { this.navigate({ search: null, status: null, page: null }); }
  retry(): void { this.retry$.next(this.retry$.value + 1); }

  sort(key: string): void {
    const q = this.query();
    const dir = q.sortBy === key && q.sortDir === 'asc' ? 'desc' : 'asc';
    this.navigate({ sortBy: key, sortDir: dir, page: null });
  }
  arrow(key: string): string {
    const q = this.query();
    return q.sortBy === key ? (q.sortDir === 'asc' ? '▲' : '▼') : '';
  }
  ariaSort(key: string): 'ascending' | 'descending' | 'none' {
    const q = this.query();
    return q.sortBy !== key ? 'none' : q.sortDir === 'asc' ? 'ascending' : 'descending';
  }

  // ---- URL helpers ----
  private navigate(change: Params): void {
    void this.router.navigate([], { relativeTo: this.route, queryParams: change, queryParamsHandling: 'merge' });
  }

  private parse(p: ParamMap): ProjectListQuery {
    const int = (key: string, fallback: number) => {
      const n = Number(p.get(key));
      return Number.isInteger(n) && n > 0 ? n : fallback;
    };
    const pageSize = int('pageSize', 20);
    const status = p.get('status') as ProjectStatus;
    const sortBy = p.get('sortBy') ?? '';
    return {
      page: int('page', 1),
      pageSize: PAGE_SIZES.includes(pageSize) ? pageSize : 20,
      search: (p.get('search') ?? '').trim().slice(0, 100),
      status: PROJECT_STATUSES.includes(status) ? status : '',
      sortBy: SORT_KEYS.includes(sortBy) ? sortBy : '',
      sortDir: p.get('sortDir') === 'desc' ? 'desc' : 'asc',
    };
  }

  private toParams(q: ProjectListQuery): Params {
    const params: Params = {};
    if (q.page > 1) params['page'] = q.page;
    if (q.pageSize !== 20) params['pageSize'] = q.pageSize;
    if (q.search) params['search'] = q.search;
    if (q.status) params['status'] = q.status;
    if (q.sortBy) { params['sortBy'] = q.sortBy; params['sortDir'] = q.sortDir; }
    return params;
  }
}