import { DatePipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, ParamMap, Params, Router, RouterLink } from '@angular/router';
import { BehaviorSubject, Subject, catchError, combineLatest, debounceTime, distinctUntilChanged, firstValueFrom, map, of, switchMap, tap } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { ISO_DATE } from '../../../core/services/date-utils';
import { messageFrom } from '../../../core/services/error-message';
import { ToastService } from '../../../core/services/toast.service';
import { Pager } from '../../../shared/components/pager/pager';
import { ProjectDto } from '../../projects/project.models';
import { ProjectsApi } from '../../projects/projects.api';
import { AttendanceApi } from '../attendance.api';
import {
  ATTENDANCE_LABEL, ATTENDANCE_PAGE_SIZES, ATTENDANCE_SORT_KEYS, ATTENDANCE_STATUSES,
} from '../attendance.constants';
import { AttendanceDto, AttendanceListQuery, AttendanceStatus } from '../attendance.models';
import { AttendanceBadge } from '../attendance-badge/attendance-badge';
import { AttendanceTabs } from '../attendance-tabs/attendance-tabs';

const DEFAULT_QUERY: AttendanceListQuery = {
  page: 1, pageSize: 20, search: '', projectId: null, status: '', from: '', to: '', sortBy: '', sortDir: 'desc',
};

@Component({
  selector: 'app-records-page',
  imports: [RouterLink, DatePipe, Pager, AttendanceBadge, AttendanceTabs],
  templateUrl: './records-page.html',
  styleUrl: './records-page.scss',
})
export class RecordsPage {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly api = inject(AttendanceApi);
  private readonly projectsApi = inject(ProjectsApi);
  private readonly auth = inject(AuthService);
  private readonly toast = inject(ToastService);

  readonly statuses = ATTENDANCE_STATUSES;
  readonly pageSizes = ATTENDANCE_PAGE_SIZES;
  readonly statusLabel = (s: AttendanceStatus) => ATTENDANCE_LABEL[s];

  readonly base = computed(() => `/${(this.auth.panel() ?? 'Admin').toLowerCase()}`);

  readonly query = signal<AttendanceListQuery>(DEFAULT_QUERY);
  readonly items = signal<AttendanceDto[]>([]);
  readonly total = signal(0);
  readonly loaded = signal(false);
  readonly loading = signal(false);
  readonly error = signal('');
  readonly searchText = signal('');
  readonly projects = signal<ProjectDto[]>([]);

  readonly hasFilters = computed(() => {
    const q = this.query();
    return !!q.search || !!q.projectId || !!q.status || !!q.from || !!q.to;
  });
  readonly sortValue = computed(() => (this.query().sortBy ? `${this.query().sortBy}:${this.query().sortDir}` : ''));

  // Options for the phone-friendly sort dropdown (desktop sorts by clicking the column headers).
  readonly sortOptions = [
    { value: '', text: 'Date, newest' },
    { value: 'date:asc', text: 'Date, oldest' },
    { value: 'worker:asc', text: 'Worker A to Z' },
    { value: 'project:asc', text: 'Project' },
    { value: 'status:asc', text: 'Status' },
    { value: 'hours:desc', text: 'Hours, highest' },
    { value: 'created:desc', text: 'Recently entered' },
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
  onPageSize(e: Event): void { this.navigate({ pageSize: Number((e.target as HTMLSelectElement).value), page: null }); }

  onFrom(e: Event): void {
    const input = e.target as HTMLInputElement;
    const q = this.query();
    if (input.value && q.to && input.value > q.to) {
      this.toast.error('The from date cannot be after the to date.');
      input.value = q.from;
      return;
    }
    this.navigate({ from: input.value || null, page: null });
  }

  onTo(e: Event): void {
    const input = e.target as HTMLInputElement;
    const q = this.query();
    if (input.value && q.from && input.value < q.from) {
      this.toast.error('The to date cannot be before the from date.');
      input.value = q.to;
      return;
    }
    this.navigate({ to: input.value || null, page: null });
  }

  onSortSelect(e: Event): void {
    const [key, dir] = (e.target as HTMLSelectElement).value.split(':');
    this.navigate(key ? { sortBy: key, sortDir: dir, page: null } : { sortBy: null, sortDir: null, page: null });
  }
  goPage(page: number): void { this.navigate({ page }); }
  clearFilters(): void { this.navigate({ search: null, projectId: null, status: null, from: null, to: null, page: null }); }
  retry(): void { this.retry$.next(this.retry$.value + 1); }

  sort(key: string): void {
    const q = this.query();
    const current = q.sortBy || 'date';
    const dir = current === key ? (q.sortDir === 'asc' ? 'desc' : 'asc') : key === 'date' ? 'desc' : 'asc';
    this.navigate({ sortBy: key, sortDir: dir, page: null });
  }
  arrow(key: string): string {
    const q = this.query();
    const current = q.sortBy || 'date';
    return current === key ? (q.sortDir === 'asc' ? '▲' : '▼') : '';
  }
  ariaSort(key: string): 'ascending' | 'descending' | 'none' {
    const q = this.query();
    const current = q.sortBy || 'date';
    return current !== key ? 'none' : q.sortDir === 'asc' ? 'ascending' : 'descending';
  }

  // ---- URL helpers ----
  private navigate(change: Params): void {
    void this.router.navigate([], { relativeTo: this.route, queryParams: change, queryParamsHandling: 'merge' });
  }

  private parse(p: ParamMap): AttendanceListQuery {
    const int = (key: string, fallback: number) => {
      const n = Number(p.get(key));
      return Number.isInteger(n) && n > 0 ? n : fallback;
    };
    const date = (key: string) => {
      const v = p.get(key) ?? '';
      return ISO_DATE.test(v) ? v : '';
    };
    const pageSize = int('pageSize', 20);
    const status = p.get('status') as AttendanceStatus;
    const sortBy = p.get('sortBy') ?? '';
    const projectId = Number(p.get('projectId'));
    return {
      page: int('page', 1),
      pageSize: ATTENDANCE_PAGE_SIZES.includes(pageSize) ? pageSize : 20,
      search: (p.get('search') ?? '').trim().slice(0, 100),
      projectId: Number.isInteger(projectId) && projectId > 0 ? projectId : null,
      status: ATTENDANCE_STATUSES.includes(status) ? status : '',
      from: date('from'),
      to: date('to'),
      sortBy: ATTENDANCE_SORT_KEYS.includes(sortBy) ? sortBy : '',
      sortDir: p.get('sortDir') === 'asc' ? 'asc' : 'desc',
    };
  }
}