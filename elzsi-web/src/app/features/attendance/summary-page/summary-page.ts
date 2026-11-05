import { Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, ParamMap, Router } from '@angular/router';
import { BehaviorSubject, catchError, combineLatest, firstValueFrom, map, of, switchMap, tap } from 'rxjs';
import { daysBetween, formatDate, ISO_DATE, startOfMonth, todayIst } from '../../../core/services/date-utils';
import { messageFrom } from '../../../core/services/error-message';
import { ToastService } from '../../../core/services/toast.service';
import { ProjectDto } from '../../projects/project.models';
import { ProjectsApi } from '../../projects/projects.api';
import { AttendanceApi } from '../attendance.api';
import { MAX_SUMMARY_DAYS } from '../attendance.constants';
import { AttendanceSummary } from '../attendance.models';
import { AttendanceTabs } from '../attendance-tabs/attendance-tabs';

@Component({
  selector: 'app-summary-page',
  imports: [AttendanceTabs],
  templateUrl: './summary-page.html',
  styleUrl: './summary-page.scss',
})
export class SummaryPage {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly api = inject(AttendanceApi);
  private readonly projectsApi = inject(ProjectsApi);
  private readonly toast = inject(ToastService);

  readonly formatDate = formatDate;
  readonly maxDays = MAX_SUMMARY_DAYS;
  readonly today = todayIst();

  readonly projects = signal<ProjectDto[]>([]);
  readonly projectId = signal<number | null>(null);
  readonly from = signal(startOfMonth(todayIst()));
  readonly to = signal(todayIst());
  readonly summary = signal<AttendanceSummary | null>(null);

  readonly loading = signal(false);
  readonly error = signal('');
  readonly downloading = signal(false);

  // Checked here first, so a bad range never reaches the server.
  readonly rangeError = computed(() => {
    const f = this.from();
    const t = this.to();
    if (t < f) return 'The to date cannot be before the from date.';
    if (daysBetween(f, t) + 1 > MAX_SUMMARY_DAYS) return `Choose a range of ${MAX_SUMMARY_DAYS} days or fewer.`;
    return '';
  });

  private readonly retry$ = new BehaviorSubject<number>(0);

  constructor() {
    void this.loadProjects();

    combineLatest([this.route.queryParamMap, this.retry$])
      .pipe(
        map(([p]) => this.parse(p)),
        tap((q) => {
          this.projectId.set(q.projectId);
          this.from.set(q.from);
          this.to.set(q.to);
          this.error.set('');
        }),
        switchMap((q) => {
          if (!q.projectId || this.rangeError()) return of(null);
          this.loading.set(true);
          return this.api.summary(q.projectId, q.from, q.to).pipe(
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
        this.summary.set(res);
      });
  }

  private async loadProjects(): Promise<void> {
    try {
      this.projects.set((await firstValueFrom(this.projectsApi.list({ pageSize: 100 }))).items);
    } catch (e) {
      this.error.set(messageFrom(e));
    }
  }

  private parse(p: ParamMap): { projectId: number | null; from: string; to: string } {
    const pid = Number(p.get('projectId'));
    const f = p.get('from') ?? '';
    const t = p.get('to') ?? '';
    return {
      projectId: Number.isInteger(pid) && pid > 0 ? pid : null,
      from: ISO_DATE.test(f) ? f : startOfMonth(this.today),
      to: ISO_DATE.test(t) ? t : this.today,
    };
  }

  private go(change: Record<string, string | null>): void {
    void this.router.navigate([], { relativeTo: this.route, queryParams: change, queryParamsHandling: 'merge' });
  }

  onProject(e: Event): void { this.go({ projectId: (e.target as HTMLSelectElement).value || null }); }
  onFrom(e: Event): void { this.go({ from: (e.target as HTMLInputElement).value || null }); }
  onTo(e: Event): void { this.go({ to: (e.target as HTMLInputElement).value || null }); }
  retry(): void { this.retry$.next(this.retry$.value + 1); }

  async download(): Promise<void> {
    const id = this.projectId();
    const s = this.summary();
    if (!id || !s || this.downloading()) return;

    this.downloading.set(true);
    try {
      const blob = await firstValueFrom(this.api.exportCsv(id, this.from(), this.to()));
      const safe = s.projectCode.replace(/[^A-Za-z0-9_-]/g, '_');
      const url = URL.createObjectURL(blob);
      const link = document.createElement('a');
      link.href = url;
      link.download = `attendance-${safe}-${this.from()}-to-${this.to()}.csv`;
      link.click();
      URL.revokeObjectURL(url);
    } catch (e) {
      this.toast.error(messageFrom(e));
    } finally {
      this.downloading.set(false);
    }
  }
}