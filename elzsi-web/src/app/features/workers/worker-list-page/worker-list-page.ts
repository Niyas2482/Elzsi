import { CurrencyPipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, ParamMap, Params, Router, RouterLink } from '@angular/router';
import { BehaviorSubject, Subject, catchError, combineLatest, debounceTime, distinctUntilChanged, firstValueFrom, map, of, switchMap, tap } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { messageFrom } from '../../../core/services/error-message';
import { Pager } from '../../../shared/components/pager/pager';
import { ProjectDto } from '../../projects/project.models';
import { ProjectsApi } from '../../projects/projects.api';
import { TradeDto } from '../../trades/trade.models';
import { TradesApi } from '../../trades/trades.api';
import { WageType, WorkerDto, WorkerListQuery, WorkerStatus } from '../worker.models';
import { WAGE_UNIT, WORKER_PAGE_SIZES, WORKER_SORT_KEYS, WORKER_STATUSES, WORKER_STATUS_LABEL } from '../worker.constants';
import { WorkerListState } from '../worker-list-state';
import { WorkerStatusBadge } from '../worker-status-badge/worker-status-badge';
import { WorkersApi } from '../workers.api';

const DEFAULT_QUERY: WorkerListQuery = {
  page: 1, pageSize: 20, search: '', status: '', tradeId: null, projectId: null, sortBy: '', sortDir: 'asc',
};

@Component({
  selector: 'app-worker-list-page',
  imports: [RouterLink, CurrencyPipe, Pager, WorkerStatusBadge],
  templateUrl: './worker-list-page.html',
  styleUrl: './worker-list-page.scss',
})
export class WorkerListPage {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly api = inject(WorkersApi);
  private readonly tradesApi = inject(TradesApi);
  private readonly projectsApi = inject(ProjectsApi);
  private readonly auth = inject(AuthService);
  private readonly listState = inject(WorkerListState);

  readonly statuses = WORKER_STATUSES;
  readonly pageSizes = WORKER_PAGE_SIZES;
  readonly statusLabel = (s: WorkerStatus) => WORKER_STATUS_LABEL[s];
  readonly wageUnit = (t: WageType) => WAGE_UNIT[t];

  readonly base = computed(() => `/${(this.auth.panel() ?? 'Admin').toLowerCase()}`);
  readonly canCreate = computed(() => this.auth.hasPermission('workers.write'));

  readonly query = signal<WorkerListQuery>(DEFAULT_QUERY);
  readonly items = signal<WorkerDto[]>([]);
  readonly total = signal(0);
  readonly loaded = signal(false);
  readonly loading = signal(false);
  readonly error = signal('');
  readonly searchText = signal('');
  readonly trades = signal<TradeDto[]>([]);
  readonly projects = signal<ProjectDto[]>([]);

  readonly hasFilters = computed(() => {
    const q = this.query();
    return !!q.search || !!q.status || !!q.tradeId || !!q.projectId;
  });
  readonly sortValue = computed(() => (this.query().sortBy ? `${this.query().sortBy}:${this.query().sortDir}` : ''));

  // Options for the phone-friendly sort dropdown (desktop sorts by clicking the column headers).
  readonly sortOptions = [
    { value: '', text: 'Newest first' },
    { value: 'name:asc', text: 'Name A to Z' },
    { value: 'name:desc', text: 'Name Z to A' },
    { value: 'code:asc', text: 'Code' },
    { value: 'trade:asc', text: 'Trade' },
    { value: 'joiningdate:desc', text: 'Joined, latest' },
    { value: 'joiningdate:asc', text: 'Joined, earliest' },
    { value: 'status:asc', text: 'Status' },
  ];

  private readonly search$ = new Subject<string>();
  private readonly retry$ = new BehaviorSubject<number>(0);

  constructor() {
    void this.loadLookups();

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

  private async loadLookups(): Promise<void> {
    try {
      this.trades.set(await firstValueFrom(this.tradesApi.list(false)));
    } catch { /* the filter just stays empty */ }
    try {
      this.projects.set((await firstValueFrom(this.projectsApi.list({ pageSize: 100 }))).items);
    } catch { /* the filter just stays empty */ }
  }

  // ---- actions ----
  onSearch(e: Event): void {
    const value = (e.target as HTMLInputElement).value;
    this.searchText.set(value);
    this.search$.next(value);
  }
  onStatus(e: Event): void { this.navigate({ status: (e.target as HTMLSelectElement).value || null, page: null }); }
  onTrade(e: Event): void { this.navigate({ tradeId: (e.target as HTMLSelectElement).value || null, page: null }); }
  onProject(e: Event): void { this.navigate({ projectId: (e.target as HTMLSelectElement).value || null, page: null }); }
  onPageSize(e: Event): void { this.navigate({ pageSize: Number((e.target as HTMLSelectElement).value), page: null }); }
  onSortSelect(e: Event): void {
    const [key, dir] = (e.target as HTMLSelectElement).value.split(':');
    this.navigate(key ? { sortBy: key, sortDir: dir, page: null } : { sortBy: null, sortDir: null, page: null });
  }
  goPage(page: number): void { this.navigate({ page }); }
  clearFilters(): void { this.navigate({ search: null, status: null, tradeId: null, projectId: null, page: null }); }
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

  private parse(p: ParamMap): WorkerListQuery {
    const int = (key: string, fallback: number) => {
      const n = Number(p.get(key));
      return Number.isInteger(n) && n > 0 ? n : fallback;
    };
    const optionalId = (key: string): number | null => {
      const n = Number(p.get(key));
      return Number.isInteger(n) && n > 0 ? n : null;
    };
    const pageSize = int('pageSize', 20);
    const status = p.get('status') as WorkerStatus;
    const sortBy = p.get('sortBy') ?? '';
    return {
      page: int('page', 1),
      pageSize: WORKER_PAGE_SIZES.includes(pageSize) ? pageSize : 20,
      search: (p.get('search') ?? '').trim().slice(0, 100),
      status: WORKER_STATUSES.includes(status) ? status : '',
      tradeId: optionalId('tradeId'),
      projectId: optionalId('projectId'),
      sortBy: WORKER_SORT_KEYS.includes(sortBy) ? sortBy : '',
      sortDir: p.get('sortDir') === 'desc' ? 'desc' : 'asc',
    };
  }

  private toParams(q: WorkerListQuery): Params {
    const params: Params = {};
    if (q.page > 1) params['page'] = q.page;
    if (q.pageSize !== 20) params['pageSize'] = q.pageSize;
    if (q.search) params['search'] = q.search;
    if (q.status) params['status'] = q.status;
    if (q.tradeId) params['tradeId'] = q.tradeId;
    if (q.projectId) params['projectId'] = q.projectId;
    if (q.sortBy) { params['sortBy'] = q.sortBy; params['sortDir'] = q.sortDir; }
    return params;
  }
}