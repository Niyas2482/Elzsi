import { DatePipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, ParamMap, Params, Router, RouterLink } from '@angular/router';
import { BehaviorSubject, Subject, catchError, combineLatest, debounceTime, distinctUntilChanged, firstValueFrom, map, of, switchMap, tap } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { messageFrom } from '../../../core/services/error-message';
import { Pager } from '../../../shared/components/pager/pager';
import { ProgressBar } from '../../../shared/components/progress-bar/progress-bar';
import { ProjectDto } from '../../projects/project.models';
import { ProjectsApi } from '../../projects/projects.api';
import {
  TASK_PAGE_SIZES, TASK_PRIORITIES, TASK_PRIORITY_LABEL, TASK_SORT_KEYS, TASK_STATUSES, TASK_STATUS_LABEL,
} from '../task.constants';
import { TaskDto, TaskListQuery, TaskPriority, TaskStatus } from '../task.models';
import { TaskBadge } from '../task-badge/task-badge';
import { TaskListState } from '../task-list-state';
import { TasksApi } from '../tasks.api';

const DEFAULT_QUERY: TaskListQuery = {
  page: 1, pageSize: 20, search: '', status: '', priority: '', projectId: null,
  level: '', overdue: false, sortBy: '', sortDir: 'asc', view: 'list',
};

@Component({
  selector: 'app-task-list-page',
  imports: [RouterLink, DatePipe, Pager, ProgressBar, TaskBadge],
  templateUrl: './task-list-page.html',
  styleUrl: './task-list-page.scss',
})
export class TaskListPage {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly api = inject(TasksApi);
  private readonly projectsApi = inject(ProjectsApi);
  private readonly auth = inject(AuthService);
  private readonly listState = inject(TaskListState);

  readonly statuses = TASK_STATUSES;
  readonly priorities = TASK_PRIORITIES;
  readonly pageSizes = TASK_PAGE_SIZES;
  readonly statusLabel = (s: TaskStatus) => TASK_STATUS_LABEL[s];
  readonly priorityLabel = (p: TaskPriority) => TASK_PRIORITY_LABEL[p];

  readonly base = computed(() => `/${(this.auth.panel() ?? 'Admin').toLowerCase()}`);
  // Only an admin makes main tasks. A manager adds sub-tasks from inside a task.
  readonly canCreateMain = computed(() => this.auth.hasPermission('tasks.assign'));

  readonly query = signal<TaskListQuery>(DEFAULT_QUERY);
  readonly items = signal<TaskDto[]>([]);
  readonly total = signal(0);
  readonly loaded = signal(false);
  readonly loading = signal(false);
  readonly error = signal('');
  readonly searchText = signal('');
  readonly projects = signal<ProjectDto[]>([]);

  readonly isBoard = computed(() => this.query().view === 'board');
  readonly hasFilters = computed(() => {
    const q = this.query();
    return !!q.search || !!q.status || !!q.priority || !!q.projectId || !!q.level || q.overdue;
  });
  readonly sortValue = computed(() => (this.query().sortBy ? `${this.query().sortBy}:${this.query().sortDir}` : ''));

  readonly columns = computed(() =>
    TASK_STATUSES.map((s) => ({ status: s, items: this.items().filter((t) => t.status === s) })),
  );

  // Options for the phone-friendly sort dropdown (desktop sorts by clicking the column headers).
  readonly sortOptions = [
    { value: '', text: 'Due date, soonest' },
    { value: 'due:desc', text: 'Due date, latest' },
    { value: 'priority:desc', text: 'Priority, highest' },
    { value: 'title:asc', text: 'Title A to Z' },
    { value: 'progress:asc', text: 'Progress, lowest' },
    { value: 'progress:desc', text: 'Progress, highest' },
    { value: 'status:asc', text: 'Status' },
    { value: 'created:desc', text: 'Newest first' },
  ];

  private readonly search$ = new Subject<string>();
  private readonly retry$ = new BehaviorSubject<number>(0);

  constructor() {
    void this.loadProjects();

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
        switchMap((q) => {
          const board = q.view === 'board';          // the board shows up to 100 tasks, no paging
          return this.api.list({ ...q, page: board ? 1 : q.page, pageSize: board ? 100 : q.pageSize }).pipe(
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

        // If the URL asked for a page that no longer exists, jump to the last one.
        if (this.query().view === 'list') {
          const pages = Math.max(1, Math.ceil(res.totalCount / res.pageSize));
          if (res.page > pages) this.goPage(pages);
        }
      });
  }

  private async loadProjects(): Promise<void> {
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
  onProject(e: Event): void { this.navigate({ projectId: (e.target as HTMLSelectElement).value || null, page: null }); }
  onStatus(e: Event): void { this.navigate({ status: (e.target as HTMLSelectElement).value || null, page: null }); }
  onPriority(e: Event): void { this.navigate({ priority: (e.target as HTMLSelectElement).value || null, page: null }); }
  onLevel(e: Event): void { this.navigate({ level: (e.target as HTMLSelectElement).value || null, page: null }); }
  onOverdue(e: Event): void { this.navigate({ overdue: (e.target as HTMLInputElement).checked ? 'true' : null, page: null }); }
  onPageSize(e: Event): void { this.navigate({ pageSize: Number((e.target as HTMLSelectElement).value), page: null }); }
  onSortSelect(e: Event): void {
    const [key, dir] = (e.target as HTMLSelectElement).value.split(':');
    this.navigate(key ? { sortBy: key, sortDir: dir, page: null } : { sortBy: null, sortDir: null, page: null });
  }
  setView(view: 'list' | 'board'): void { this.navigate({ view: view === 'board' ? 'board' : null, page: null }); }
  goPage(page: number): void { this.navigate({ page }); }
  clearFilters(): void {
    this.navigate({ search: null, status: null, priority: null, projectId: null, level: null, overdue: null, page: null });
  }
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

  private parse(p: ParamMap): TaskListQuery {
    const int = (key: string, fallback: number) => {
      const n = Number(p.get(key));
      return Number.isInteger(n) && n > 0 ? n : fallback;
    };
    const pageSize = int('pageSize', 20);
    const status = p.get('status') as TaskStatus;
    const priority = p.get('priority') as TaskPriority;
    const level = p.get('level');
    const sortBy = p.get('sortBy') ?? '';
    const projectId = Number(p.get('projectId'));
    return {
      page: int('page', 1),
      pageSize: TASK_PAGE_SIZES.includes(pageSize) ? pageSize : 20,
      search: (p.get('search') ?? '').trim().slice(0, 100),
      status: TASK_STATUSES.includes(status) ? status : '',
      priority: TASK_PRIORITIES.includes(priority) ? priority : '',
      projectId: Number.isInteger(projectId) && projectId > 0 ? projectId : null,
      level: level === 'top' || level === 'sub' ? level : '',
      overdue: p.get('overdue') === 'true',
      sortBy: TASK_SORT_KEYS.includes(sortBy) ? sortBy : '',
      sortDir: p.get('sortDir') === 'desc' ? 'desc' : 'asc',
      view: p.get('view') === 'board' ? 'board' : 'list',
    };
  }

  private toParams(q: TaskListQuery): Params {
    const params: Params = {};
    if (q.page > 1) params['page'] = q.page;
    if (q.pageSize !== 20) params['pageSize'] = q.pageSize;
    if (q.search) params['search'] = q.search;
    if (q.status) params['status'] = q.status;
    if (q.priority) params['priority'] = q.priority;
    if (q.projectId) params['projectId'] = q.projectId;
    if (q.level) params['level'] = q.level;
    if (q.overdue) params['overdue'] = 'true';
    if (q.sortBy) { params['sortBy'] = q.sortBy; params['sortDir'] = q.sortDir; }
    if (q.view === 'board') params['view'] = 'board';
    return params;
  }
}