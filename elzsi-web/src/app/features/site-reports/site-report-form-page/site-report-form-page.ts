import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { HasUnsavedChanges } from '../../../core/guards/unsaved-changes.guard';
import { addDays, todayIst } from '../../../core/services/date-utils';
import { messageFrom } from '../../../core/services/error-message';
import { ToastService } from '../../../core/services/toast.service';
import { applyServerErrors, errorText } from '../../../shared/validators/form-errors';
import { ProjectDto } from '../../projects/project.models';
import { ProjectsApi } from '../../projects/projects.api';
import { WEATHER } from '../site-report.constants';
import { SiteReportBody, SiteReportDto, WorkforceSuggestion } from '../site-report.models';
import { SiteReportsApi } from '../site-reports.api';

const LABELS: Record<string, string> = {
  projectId: 'Project', reportDate: 'Report date', weatherCondition: 'Weather', workCompleted: 'Work completed',
  workforceCount: 'Workforce count', delays: 'Delays', safetyIssues: 'Safety issues', nextDayPlan: 'Next-day plan',
};

const OVERRIDES: Record<string, Record<string, string>> = {
  projectId: { min: 'Select a project.' },
  reportDate: { required: 'Report date is required.' },
  workCompleted: { required: 'Describe the work completed.' },
  workforceCount: { min: 'Workforce count must be 0 or more.', required: 'Enter the workforce count.' },
};

@Component({
  selector: 'app-site-report-form-page',
  imports: [ReactiveFormsModule, RouterLink],
  templateUrl: './site-report-form-page.html',
  styleUrl: './site-report-form-page.scss',
})
export class SiteReportFormPage implements OnInit, HasUnsavedChanges {
  private readonly fb = inject(NonNullableFormBuilder);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly api = inject(SiteReportsApi);
  private readonly projectsApi = inject(ProjectsApi);
  private readonly auth = inject(AuthService);
  private readonly toast = inject(ToastService);

  readonly weather = WEATHER;
  readonly today = todayIst();
  readonly projects = signal<ProjectDto[]>([]);
  readonly report = signal<SiteReportDto | null>(null);
  readonly reportId = signal<number | null>(null);
  readonly suggestion = signal<WorkforceSuggestion | null>(null);

  readonly loading = signal(true);
  readonly loadFailed = signal(false);
  readonly saving = signal(false);
  readonly banner = signal('');
  readonly conflict = signal(false);

  readonly isEdit = computed(() => this.reportId() !== null);
  
  readonly readOnly = computed(() => this.isEdit() && !(this.report()?.canEdit ?? false));
  readonly isAdmin = computed(() => this.auth.hasPermission('sitereports.review'));
  readonly minDate = computed(() => (this.isAdmin() ? null : addDays(this.today, -7)));
  readonly base = computed(() => `/${(this.auth.panel() ?? 'Admin').toLowerCase()}`);
  readonly backLink = computed(() =>
    this.isEdit() ? [this.base(), 'site-reports', this.reportId()] : [this.base(), 'site-reports'],
  );

  // The same rules the API applies. The API's answer is the final word.
  readonly form = this.fb.group({
    projectId: [0, [Validators.min(1)]],
    reportDate: [todayIst(), [Validators.required]],
    weatherCondition: [''],
    workCompleted: ['', [Validators.required, Validators.maxLength(4000)]],
    workforceCount: [0, [Validators.required, Validators.min(0), Validators.max(100000)]],
    delays: ['', [Validators.maxLength(2000)]],
    safetyIssues: ['', [Validators.maxLength(2000)]],
    nextDayPlan: ['', [Validators.maxLength(2000)]],
  });

  async ngOnInit(): Promise<void> {
    try {
      const idParam = this.route.snapshot.paramMap.get('id');
      const projectPage = await firstValueFrom(this.projectsApi.list({ pageSize: 100 }));
      this.projects.set(projectPage.items.filter((p) => p.status !== 'Completed'));

      if (idParam !== null) {
        const id = Number(idParam);
        if (!Number.isInteger(id) || id < 1) throw { status: 404, error: { detail: 'Report not found.' } };
        const r = await firstValueFrom(this.api.get(id));
        this.reportId.set(id);
        if (!this.projects().some((p) => p.id === r.projectId)) {
          this.projects.update((l) => [...l, { id: r.projectId, projectCode: r.projectCode, projectName: r.projectName } as ProjectDto]);
        }
        this.form.controls.projectId.disable();
        this.form.controls.reportDate.disable();
        this.fill(r);
      } else if (this.projects().length === 1) {
        this.form.controls.projectId.setValue(this.projects()[0].id);
      }
    } catch (e) {
      this.banner.set(messageFrom(e));
      this.loadFailed.set(true);
    } finally {
      this.loading.set(false);
    }
  }

  err(name: string): string | null {
    return errorText(this.form.get(name), LABELS[name], OVERRIDES[name]);
  }

  hasUnsavedChanges(): boolean {
    return this.form.dirty && !this.saving();
  }

  /** Fills the workforce count from the attendance saved for that project and day. */
  async useAttendance(): Promise<void> {
    const v = this.form.getRawValue();
    if (!v.projectId || !v.reportDate) {
      this.toast.error('Choose the project and date first.');
      return;
    }
    try {
      const s = await firstValueFrom(this.api.suggestion(v.projectId, v.reportDate));
      this.suggestion.set(s);
      if (s.markedWorkers === 0) {
        this.toast.info('No attendance is saved for that day yet. Mark the day sheet first.');
        return;
      }
      this.form.controls.workforceCount.setValue(s.workersOnSite);
      this.form.controls.workforceCount.markAsDirty();
    } catch (e) {
      this.toast.error(messageFrom(e));
    }
  }

  async save(submitAfter: boolean): Promise<void> {
    if (this.saving() || this.readOnly()) return;          // stops double submits
    this.banner.set('');
    this.conflict.set(false);
    this.form.markAllAsTouched();
    if (this.form.invalid) {
      this.banner.set('Please fix the highlighted fields.');
      return;
    }

    this.saving.set(true);
    try {
      const v = this.form.getRawValue();
      const clean = (s: string) => s.trim() || null;
      const body: SiteReportBody = {
        weatherCondition: clean(v.weatherCondition),
        workCompleted: v.workCompleted.trim(),
        workforceCount: Number(v.workforceCount),
        delays: clean(v.delays),
        safetyIssues: clean(v.safetyIssues),
        nextDayPlan: clean(v.nextDayPlan),
      };

      let saved = this.isEdit()
        ? await firstValueFrom(this.api.update(this.reportId()!, { ...body, rowVersion: this.report()!.rowVersion }))
        : await firstValueFrom(this.api.create({ ...body, projectId: v.projectId, reportDate: v.reportDate }));

      this.form.markAsPristine();

      if (submitAfter) {
        try {
          saved = await firstValueFrom(this.api.submit(saved.id));
          this.toast.success('Report submitted for review.');
        } catch (e) {
          this.toast.error(`Saved, but it could not be submitted: ${messageFrom(e)}`);
        }
      } else {
        this.toast.success(this.isEdit() ? 'Report updated.' : 'Draft saved.');
      }
      await this.router.navigate([this.base(), 'site-reports', saved.id]);
    } catch (e) {
      this.handleSaveError(e);
    } finally {
      this.saving.set(false);
    }
  }

  /** Loads the latest version after someone else changed the report. */
  async reload(): Promise<void> {
    const id = this.reportId();
    if (id === null) return;
    try {
      this.fill(await firstValueFrom(this.api.get(id)));
      this.banner.set('');
      this.conflict.set(false);
    } catch (e) {
      this.banner.set(messageFrom(e));
    }
  }

  private handleSaveError(err: unknown): void {
    const e = err as HttpErrorResponse;
    const body = e?.error;

    if (e?.status === 400 && body?.errors) {
      const unmatched = applyServerErrors(this.form, body.errors as Record<string, string[]>);
      this.banner.set(unmatched[0] ?? 'Please fix the highlighted fields.');
      return;
    }
    if (e?.status === 409 && body?.code === 'concurrency_conflict') {
      this.conflict.set(true);
      this.banner.set('Someone else changed this report while you were editing.');
      return;
    }
    this.banner.set(messageFrom(err));
  }

  private fill(r: SiteReportDto): void {
    this.report.set(r);
    this.form.reset({
      projectId: r.projectId,
      reportDate: r.reportDate,
      weatherCondition: r.weatherCondition ?? '',
      workCompleted: r.workCompleted,
      workforceCount: r.workforceCount,
      delays: r.delays ?? '',
      safetyIssues: r.safetyIssues ?? '',
      nextDayPlan: r.nextDayPlan ?? '',
    });
  }
}