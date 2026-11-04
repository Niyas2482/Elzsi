import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, ParamMap, Router, RouterLink } from '@angular/router';
import { BehaviorSubject, catchError, combineLatest, firstValueFrom, map, of, switchMap, tap } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { HasUnsavedChanges } from '../../../core/guards/unsaved-changes.guard';
import { addDays, formatDate, ISO_DATE, todayIst } from '../../../core/services/date-utils';
import { messageFrom } from '../../../core/services/error-message';
import { ToastService } from '../../../core/services/toast.service';
import { ProjectDto } from '../../projects/project.models';
import { ProjectsApi } from '../../projects/projects.api';
import { AttendanceApi } from '../attendance.api';
import { ATTENDANCE_LABEL, ATTENDANCE_STATUSES, defaultsFor, needsHours, validateEntry } from '../attendance.constants';
import { AttendanceStatus, BulkEntry, DaySheet, DaySheetRow } from '../attendance.models';
import { AttendanceBadge } from '../attendance-badge/attendance-badge';
import { AttendanceTabs } from '../attendance-tabs/attendance-tabs';

interface Draft {
  status: AttendanceStatus | '';
  hours: number | null;
  overtime: number;
  remarks: string;
}

interface SheetRow {
  data: DaySheetRow;
  draft: Draft;
  error: string;
}

@Component({
  selector: 'app-day-sheet-page',
  imports: [RouterLink, AttendanceBadge, AttendanceTabs],
  templateUrl: './day-sheet-page.html',
  styleUrl: './day-sheet-page.scss',
})
export class DaySheetPage implements HasUnsavedChanges {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly api = inject(AttendanceApi);
  private readonly projectsApi = inject(ProjectsApi);
  private readonly auth = inject(AuthService);
  private readonly toast = inject(ToastService);

  readonly statuses = ATTENDANCE_STATUSES;
  readonly statusLabel = (s: AttendanceStatus) => ATTENDANCE_LABEL[s];
  readonly needsHours = needsHours;
  readonly formatDate = formatDate;
  readonly today = todayIst();

  readonly base = computed(() => `/${(this.auth.panel() ?? 'Admin').toLowerCase()}`);

  readonly projects = signal<ProjectDto[]>([]);
  readonly projectId = signal<number | null>(null);
  readonly date = signal(todayIst());
  readonly sheet = signal<DaySheet | null>(null);
  readonly rows = signal<SheetRow[]>([]);

  readonly loading = signal(false);
  readonly projectsLoaded = signal(false);
  readonly error = signal('');
  readonly banner = signal('');
  readonly saving = signal(false);

  readonly total = computed(() => this.rows().length);
  readonly markedCount = computed(() => this.rows().filter((r) => !!r.data.attendance).length);
  readonly pendingCount = computed(() => this.total() - this.markedCount());
  readonly changedCount = computed(() => this.rows().filter((r) => !r.data.attendance && r.draft.status !== '').length);
  readonly canMark = computed(() => this.sheet()?.canMark ?? false);
  readonly isToday = computed(() => this.date() >= this.today);

  private readonly retry$ = new BehaviorSubject<number>(0);

  constructor() {
    void this.loadProjects();

    // The URL (project and date) is the single source of truth: every change reloads the sheet.
    combineLatest([this.route.queryParamMap, this.retry$])
      .pipe(
        map(([p]) => this.parse(p)),
        tap((q) => {
          this.projectId.set(q.projectId);
          this.date.set(q.date);
          this.banner.set('');
          this.error.set('');
        }),
        switchMap((q) => {
          if (!q.projectId) return of(null);
          this.loading.set(true);
          return this.api.daySheet(q.projectId, q.date).pipe(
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
        this.sheet.set(res);
        this.rows.set(res ? res.rows.map((r) => this.toRow(r)) : []);
      });
  }

  private async loadProjects(): Promise<void> {
    try {
      const list = (await firstValueFrom(this.projectsApi.list({ pageSize: 100 }))).items
        .filter((p) => p.status !== 'Completed');
      this.projects.set(list);

      // Only one project? Open it straight away.
      if (list.length === 1 && !this.projectId()) {
        void this.router.navigate([], { relativeTo: this.route, queryParams: { projectId: list[0].id }, queryParamsHandling: 'merge', replaceUrl: true });
      }
    } catch (e) {
      this.error.set(messageFrom(e));
    } finally {
      this.projectsLoaded.set(true);
    }
  }

  // ---- URL ----
  private parse(p: ParamMap): { projectId: number | null; date: string } {
    const pid = Number(p.get('projectId'));
    const raw = p.get('date') ?? '';
    const date = ISO_DATE.test(raw) && raw <= this.today ? raw : this.today;
    return { projectId: Number.isInteger(pid) && pid > 0 ? pid : null, date };
  }

  private go(change: Record<string, string | number | null>): void {
    void this.router.navigate([], { relativeTo: this.route, queryParams: change, queryParamsHandling: 'merge' });
  }

  private discardOk(): boolean {
    return this.changedCount() === 0 || confirm('You have unsaved entries. Discard them?');
  }

  onProject(e: Event): void {
    const select = e.target as HTMLSelectElement;
    if (!this.discardOk()) {
      select.value = String(this.projectId() ?? '');
      return;
    }
    this.go({ projectId: select.value || null });
  }

  onDate(e: Event): void {
    const input = e.target as HTMLInputElement;
    if (!ISO_DATE.test(input.value) || input.value > this.today) {
      input.value = this.date();
      return;
    }
    if (!this.discardOk()) {
      input.value = this.date();
      return;
    }
    this.go({ date: input.value });
  }

  shiftDay(days: number): void {
    const next = addDays(this.date(), days);
    if (next > this.today || !this.discardOk()) return;
    this.go({ date: next });
  }

  retry(): void {
    this.retry$.next(this.retry$.value + 1);
  }

  // ---- editing the rows ----
  private toRow(r: DaySheetRow): SheetRow {
    return { data: r, draft: { status: '', hours: null, overtime: 0, remarks: '' }, error: '' };
  }

  private patch(index: number, change: (r: SheetRow) => SheetRow): void {
    this.rows.update((list) => list.map((r, i) => (i === index ? change(r) : r)));
  }

  setStatus(index: number, value: string): void {
    const status = value as AttendanceStatus | '';
    const d = defaultsFor(status);
    this.patch(index, (r) => ({
      ...r, error: '', draft: { ...r.draft, status, hours: d.hours, overtime: d.overtime },
    }));
  }

  setHours(index: number, e: Event): void {
    const v = (e.target as HTMLInputElement).value;
    this.patch(index, (r) => ({ ...r, error: '', draft: { ...r.draft, hours: v === '' ? null : Number(v) } }));
  }

  setOvertime(index: number, e: Event): void {
    const v = (e.target as HTMLInputElement).value;
    this.patch(index, (r) => ({ ...r, error: '', draft: { ...r.draft, overtime: v === '' ? 0 : Number(v) } }));
  }

  setRemarks(index: number, e: Event): void {
    const v = (e.target as HTMLInputElement).value;
    this.patch(index, (r) => ({ ...r, draft: { ...r.draft, remarks: v } }));
  }

  markAllPresent(): void {
    const d = defaultsFor('Present');
    this.rows.update((list) => list.map((r) =>
      r.data.attendance || r.draft.status !== ''
        ? r
        : { ...r, error: '', draft: { ...r.draft, status: 'Present' as const, hours: d.hours, overtime: d.overtime } },
    ));
  }

  clearDrafts(): void {
    this.rows.update((list) => list.map((r) => this.toRow(r.data)));
    this.banner.set('');
  }

  // The same rules the API applies. The API's answer is the final word.
  private problemOf(r: SheetRow): string | null {
    const rule = validateEntry(r.draft.status, r.draft.hours, r.draft.overtime);
    if (rule) return rule;
    if (needsHours(r.draft.status) && r.draft.hours !== null && r.data.otherProjectHours + r.draft.hours > 24) {
      return `Already ${r.data.otherProjectHours} h on other projects today. The limit is 24 h a day.`;
    }
    return null;
  }

  hasUnsavedChanges(): boolean {
    return this.changedCount() > 0 && !this.saving();
  }

  async save(): Promise<void> {
    const sheet = this.sheet();
    if (!sheet || !sheet.canMark || this.saving()) return;          // stops double submits

    this.banner.set('');
    const checked = this.rows().map((r) => ({ ...r, error: '' }));
    const sent: number[] = [];                                      // which sheet row each sent entry came from
    const entries: BulkEntry[] = [];
    let bad = false;

    checked.forEach((r, i) => {
      if (r.data.attendance || r.draft.status === '') return;
      const problem = this.problemOf(r);
      if (problem) {
        r.error = problem;
        bad = true;
        return;
      }
      sent.push(i);
      entries.push({
        workerId: r.data.workerId,
        status: r.draft.status as AttendanceStatus,
        hoursWorked: needsHours(r.draft.status) ? r.draft.hours : null,
        overtimeHours: r.draft.status === 'Overtime' ? r.draft.overtime : 0,
        remarks: r.draft.remarks.trim() || null,
      });
    });

    this.rows.set(checked);
    if (bad) {
      this.banner.set('Please fix the highlighted rows.');
      return;
    }
    if (entries.length === 0) {
      this.banner.set('Choose a status for at least one worker.');
      return;
    }

    this.saving.set(true);
    try {
      const res = await firstValueFrom(this.api.bulk(sheet.projectId, sheet.date, entries));
      this.toast.success(`${res.created} attendance ${res.created === 1 ? 'entry' : 'entries'} saved.`);
      this.retry();                                                 // reload: the saved rows now show as marked
    } catch (e) {
      this.handleSaveError(e, sent);
    } finally {
      this.saving.set(false);
    }
  }

  private handleSaveError(err: unknown, sent: number[]): void {
    const e = err as HttpErrorResponse;
    const errors = e?.error?.errors as Record<string, string[]> | undefined;

    if (e?.status === 400 && errors) {
      const byRow = new Map<number, string>();
      const general: string[] = [];
      for (const [key, messages] of Object.entries(errors)) {
        const m = /^Entries\[(\d+)\]/i.exec(key);
        const target = m ? sent[Number(m[1])] : undefined;
        if (target !== undefined && messages.length) byRow.set(target, messages[0]);
        else if (messages.length) general.push(messages[0]);
      }
      this.rows.update((list) => list.map((r, i) => (byRow.has(i) ? { ...r, error: byRow.get(i)! } : r)));
      this.banner.set(general[0] ?? 'Nothing was saved. Fix the highlighted rows and save again.');
      return;
    }
    if (e?.status === 409) {
      this.banner.set(e?.error?.detail ?? 'Someone else changed this day. Reload the sheet and try again.');
      return;
    }
    this.banner.set(messageFrom(err));
  }
}