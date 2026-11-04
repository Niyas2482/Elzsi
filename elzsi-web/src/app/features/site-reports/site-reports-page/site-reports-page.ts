import { DatePipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, ParamMap, Params, Router, RouterLink } from '@angular/router';
import { BehaviorSubject, Subject, catchError, combineLatest, debounceTime, distinctUntilChanged, firstValueFrom, map, of, switchMap, tap } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { messageFrom } from '../../../core/services/error-message';
import { Pager } from '../../../shared/components/pager/pager';
import { ProjectDto } from '../../projects/project.models';
import { ProjectsApi } from '../../projects/projects.api';
import { REPORT_LABEL, REPORT_STATUSES } from '../site-report.constants';
import { SiteReportDto, SiteReportStatus } from '../site-report.models';
import { SiteReportBadge } from '../site-report-badge/site-report-badge';
import { SiteReportsApi } from '../site-reports.api';

interface Query { page: number; search: string; projectId: number | null; status: SiteReportStatus | ''; mine: boolean; sort: string; }

const PAGE_SIZE = 20;

@Component({
  selector: 'app-site-reports-page',
  imports: [RouterLink, DatePipe, Pager, SiteReportBadge],
  templateUrl: './site-reports-page.html',
  styleUrl: './site-reports-page.scss',
})
export class SiteReportsPage {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly api = inject(SiteReportsApi);
  private readonly projectsApi = inject(ProjectsApi);
  private readonly auth = inject(AuthService);

  readonly pageSize = PAGE_SIZE;
  readonly statuses = REPORT_STATUSES;
  readonly statusLabel = (s: SiteReportStatus) => REPORT_LABEL[s];
  readonly base = computed(() => `/${(this.auth.panel() ?? 'Admin').toLowerCase()}`);
  readonly canCreate = computed(() => this.auth.hasPermission('sitereports.write'));

  readonly query = signal<Query>({ page: 1, search: '', projectId: null, status: '', mine: false, sort: '' });
  readonly items = signal<SiteReportDto[]>([]);
  readonly total = signal(0);
  readonly loaded = signal(false);
  readonly loading = signal(false);
  readonly error = signal('');
  readonly searchText = signal('');
  readonly projects = signal<ProjectDto[]>([]);

  readonly hasFilters = computed(() => {
    const q = this.query();
    return !!q.search || !!q.projectId || !!q.status || q.mine;
  });

  readonly sortOptions = [
    { value: '', text: 'Date, newest' },
    { value: 'date:asc', text: 'Date, oldest' },
    { value: 'project:asc', text: 'Project' },
    { value: 'status:asc', text: 'Status' },
    { value: 'workforce:desc', text: 'Workforce, highest' },
  ];

  private readonly search$ = new Subject<string>();
  private readonly retry$ = new BehaviorSubject<number>(0);

  constructor() {
    void this.loadProjects();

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
          return this.api.list({ page: q.page, pageSize: PAGE_SIZE, search: q.search, projectId: q.projectId, status: q.status, mine: q.mine || undefined, sortBy, sortDir }).pipe(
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

  private async loadProjects(): Promise<void> {
    try {
      this.projects.set((await firstValueFrom(this.projectsApi.list({ pageSize: 100 }))).items);
    } catch { /* the filter just stays empty */ }
  }

  onSearch(e: Event): void {
    const value = (e.target as HTMLInputElement).value;
    this.searchText.set(value);
    this.search$.next(value);
  }
  onProject(e: Event): void { this.navigate({ projectId: (e.target as HTMLSelectElement).value || null, page: null }); }
  onStatus(e: Event): void { this.navigate({ status: (e.target as HTMLSelectElement).value || null, page: null }); }
  onMine(e: Event): void { this.navigate({ mine: (e.target as HTMLInputElement).checked ? 'true' : null, page: null }); }
  onSort(e: Event): void { this.navigate({ sort: (e.target as HTMLSelectElement).value || null, page: null }); }
  goPage(page: number): void { this.navigate({ page }); }
  clearFilters(): void { this.navigate({ search: null, projectId: null, status: null, mine: null, page: null }); }
  retry(): void { this.retry$.next(this.retry$.value + 1); }

  private navigate(change: Params): void {
    void this.router.navigate([], { relativeTo: this.route, queryParams: change, queryParamsHandling: 'merge' });
  }

  private parse(p: ParamMap): Query {
    const page = Number(p.get('page'));
    const projectId = Number(p.get('projectId'));
    const status = p.get('status') as SiteReportStatus;
    const sort = p.get('sort') ?? '';
    return {
      page: Number.isInteger(page) && page > 0 ? page : 1,
      search: (p.get('search') ?? '').trim().slice(0, 100),
      projectId: Number.isInteger(projectId) && projectId > 0 ? projectId : null,
      status: REPORT_STATUSES.includes(status) ? status : '',
      mine: p.get('mine') === 'true',
      sort: this.sortOptions.some((o) => o.value === sort) ? sort : '',
    };
  }
}
