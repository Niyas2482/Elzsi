import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { AbstractControl, NonNullableFormBuilder, ReactiveFormsModule, ValidatorFn, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { HasUnsavedChanges } from '../../../core/guards/unsaved-changes.guard';
import { todayIst } from '../../../core/services/date-utils';
import { messageFrom } from '../../../core/services/error-message';
import { ToastService } from '../../../core/services/toast.service';
import { applyServerErrors, errorText } from '../../../shared/validators/form-errors';
import { maxDecimals } from '../../../shared/validators/money.validator';
import { ProjectDto } from '../../projects/project.models';
import { ProjectsApi } from '../../projects/projects.api';
import { ContractDto, ContractBody, SubcontractorDto } from '../subcontractor.models';
import { ContractsApi, SubcontractorsApi } from '../subcontractors.api';

// End date cannot be earlier than the start date (ISO dates compare correctly as text).
const dateRange: ValidatorFn = (group: AbstractControl) => {
  const start = group.get('startDate')?.value as string;
  const end = group.get('endDate')?.value as string;
  return start && end && end < start ? { dateRange: true } : null;
};

const LABELS: Record<string, string> = {
  projectId: 'Project', subcontractorId: 'Subcontractor', scope: 'Scope of work', contractValue: 'Contract value',
  retentionPercent: 'Retention', startDate: 'Start date', endDate: 'End date',
};

const OVERRIDES: Record<string, Record<string, string>> = {
  projectId: { min: 'Select a project.' },
  subcontractorId: { min: 'Select a subcontractor.' },
  contractValue: { min: 'Contract value must be more than zero.', required: 'Contract value is required.' },
  retentionPercent: { min: 'Retention cannot be negative.', max: 'Retention cannot be more than 100.' },
  startDate: { required: 'Start date is required.' },
  endDate: { required: 'End date is required.' },
};

@Component({
  selector: 'app-contract-form-page',
  imports: [ReactiveFormsModule, RouterLink],
  templateUrl: './contract-form-page.html',
  styleUrl: './contract-form-page.scss',
})
export class ContractFormPage implements OnInit, HasUnsavedChanges {
  private readonly fb = inject(NonNullableFormBuilder);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly api = inject(ContractsApi);
  private readonly projectsApi = inject(ProjectsApi);
  private readonly subsApi = inject(SubcontractorsApi);
  private readonly auth = inject(AuthService);
  private readonly toast = inject(ToastService);

  readonly projects = signal<{ id: number; name: string }[]>([]);
  readonly subs = signal<{ id: number; name: string }[]>([]);
  readonly contract = signal<ContractDto | null>(null);
  readonly contractId = signal<number | null>(null);

  readonly loading = signal(true);
  readonly loadFailed = signal(false);
  readonly saving = signal(false);
  readonly banner = signal('');
  readonly conflict = signal(false);

  readonly isEdit = computed(() => this.contractId() !== null);
  readonly readOnly = computed(() => this.isEdit() && !(this.contract()?.canEdit ?? false));
  readonly base = computed(() => `/${(this.auth.panel() ?? 'Admin').toLowerCase()}`);
  readonly backLink = computed(() =>
    this.isEdit() ? [this.base(), 'contracts', this.contractId()] : [this.base(), 'contracts'],
  );

  // The same rules the API applies. The API's answer is the final word.
  readonly form = this.fb.group(
    {
      projectId: [0, [Validators.min(1)]],
      subcontractorId: [0, [Validators.min(1)]],
      scope: ['', [Validators.required, Validators.maxLength(1000)]],
      contractValue: [0, [Validators.required, Validators.min(0.01), Validators.max(9_999_999_999_999), maxDecimals(2)]],
      retentionPercent: [0, [Validators.required, Validators.min(0), Validators.max(100), maxDecimals(2)]],
      startDate: [todayIst(), [Validators.required]],
      endDate: ['', [Validators.required]],
    },
    { validators: dateRange },
  );

  async ngOnInit(): Promise<void> {
    try {
      const idParam = this.route.snapshot.paramMap.get('id');
      const qp = this.route.snapshot.queryParamMap;

      const [projectPage, subPage] = await Promise.all([
        firstValueFrom(this.projectsApi.list({ pageSize: 100 })),
        firstValueFrom(this.subsApi.list({ pageSize: 100, isActive: true, sortBy: 'name' })),
      ]);
      const open = (projectPage.items as ProjectDto[]).filter((p) => p.status !== 'Completed');
      this.projects.set(open.map((p) => ({ id: p.id, name: `${p.projectCode} · ${p.projectName}` })));
      this.subs.set((subPage.items as SubcontractorDto[]).map((s) => ({ id: s.id, name: s.name })));

      if (idParam !== null) {
        const id = Number(idParam);
        if (!Number.isInteger(id) || id < 1) throw { status: 404, error: { detail: 'Contract not found.' } };
        const c = await firstValueFrom(this.api.get(id));
        this.contractId.set(id);
        this.ensure(this.projects, c.projectId, `${c.projectCode} · ${c.projectName}`);
        this.ensure(this.subs, c.subcontractorId, c.subcontractorName);
        this.form.controls.projectId.disable();
        this.form.controls.subcontractorId.disable();
        this.fill(c);
      } else {
        const pid = Number(qp.get('projectId'));
        const sid = Number(qp.get('subcontractorId'));
        if (pid && this.projects().some((p) => p.id === pid)) this.form.controls.projectId.setValue(pid);
        if (sid && this.subs().some((s) => s.id === sid)) this.form.controls.subcontractorId.setValue(sid);
      }
    } catch (e) {
      this.banner.set(messageFrom(e));
      this.loadFailed.set(true);
    } finally {
      this.loading.set(false);
    }
  }

  err(name: string): string | null {
    const control = this.form.get(name);
    const own = errorText(control, LABELS[name], OVERRIDES[name]);
    if (own) return own;
    if (name === 'endDate' && this.form.hasError('dateRange') && (control?.touched || control?.dirty)) {
      return 'End date cannot be earlier than the start date.';
    }
    return null;
  }

  hasUnsavedChanges(): boolean {
    return this.form.dirty && !this.saving();
  }

  async save(): Promise<void> {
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
      const body: ContractBody = {
        scope: v.scope.trim(),
        contractValue: Number(v.contractValue),
        retentionPercent: Number(v.retentionPercent),
        startDate: v.startDate,
        endDate: v.endDate,
      };

      const saved = this.isEdit()
        ? await firstValueFrom(this.api.update(this.contractId()!, { ...body, rowVersion: this.contract()!.rowVersion }))
        : await firstValueFrom(this.api.create({ ...body, projectId: v.projectId, subcontractorId: v.subcontractorId }));

      this.form.markAsPristine();
      this.toast.success(this.isEdit() ? 'Contract updated.' : `Contract ${saved.contractNumber} created as a draft.`);
      await this.router.navigate([this.base(), 'contracts', saved.id]);
    } catch (e) {
      this.handleSaveError(e);
    } finally {
      this.saving.set(false);
    }
  }

  /** Loads the latest version after someone else changed the contract. */
  async reload(): Promise<void> {
    const id = this.contractId();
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
      this.banner.set('Someone else changed this contract while you were editing.');
      return;
    }
    this.banner.set(messageFrom(err));
  }

  private fill(c: ContractDto): void {
    this.contract.set(c);
    this.form.reset({
      projectId: c.projectId,
      subcontractorId: c.subcontractorId,
      scope: c.scope,
      contractValue: c.contractValue,
      retentionPercent: c.retentionPercent,
      startDate: c.startDate,
      endDate: c.endDate,
    });
  }

  // Keeps the current project or company visible even if it is no longer in the dropdown list.
  private ensure(list: ReturnType<typeof signal<{ id: number; name: string }[]>>, id: number, name: string): void {
    if (!list().some((x) => x.id === id)) list.update((l) => [...l, { id, name }]);
  }
}