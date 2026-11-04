import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { AbstractControl, NonNullableFormBuilder, ReactiveFormsModule, ValidatorFn, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { HasUnsavedChanges } from '../../../core/guards/unsaved-changes.guard';
import { LookupItem } from '../../../core/models/common.models';
import { messageFrom } from '../../../core/services/error-message';
import { LookupApi } from '../../../core/services/lookup.api';
import { ToastService } from '../../../core/services/toast.service';
import { applyServerErrors, errorText } from '../../../shared/validators/form-errors';
import { maxDecimals } from '../../../shared/validators/money.validator';
import { PROJECT_CATEGORIES, PROJECT_CODE_PATTERN } from '../project.constants';
import { ProjectBody, ProjectDto } from '../project.models';
import { ProjectsApi } from '../projects.api';

// End date cannot be earlier than the start date (ISO dates compare correctly as text).
const dateRange: ValidatorFn = (group: AbstractControl) => {
  const start = group.get('startDate')?.value as string;
  const end = group.get('endDate')?.value as string;
  return start && end && end < start ? { dateRange: true } : null;
};

const LABELS: Record<string, string> = {
  projectCode: 'Project code', projectName: 'Project name', clientId: 'Client', category: 'Category',
  managerId: 'Manager', city: 'City', siteAddress: 'Site address', startDate: 'Start date',
  endDate: 'End date', approvedBudget: 'Budget', description: 'Description',
};

const OVERRIDES: Record<string, Record<string, string>> = {
  clientId: { min: 'Select a client.' },
  managerId: { min: 'Select a manager.' },
  category: { required: 'Select a category.' },
  startDate: { required: 'Start date is required.' },
  endDate: { required: 'End date is required.' },
  approvedBudget: { min: 'Budget cannot be negative.', required: 'Budget is required.' },
};

@Component({
  selector: 'app-project-form-page',
  imports: [ReactiveFormsModule, RouterLink],
  templateUrl: './project-form-page.html',
  styleUrl: './project-form-page.scss',
})
export class ProjectFormPage implements OnInit, HasUnsavedChanges {
  private readonly fb = inject(NonNullableFormBuilder);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly api = inject(ProjectsApi);
  private readonly lookup = inject(LookupApi);
  private readonly auth = inject(AuthService);
  private readonly toast = inject(ToastService);

  readonly categories = PROJECT_CATEGORIES;
  readonly clients = signal<LookupItem[]>([]);
  readonly managers = signal<LookupItem[]>([]);
  readonly project = signal<ProjectDto | null>(null);
  readonly projectId = signal<number | null>(null);

  readonly loading = signal(true);
  readonly loadFailed = signal(false);
  readonly saving = signal(false);
  readonly banner = signal('');
  readonly conflict = signal(false);

  readonly isEdit = computed(() => this.projectId() !== null);
  readonly readOnly = computed(() => this.project()?.status === 'Completed');
  readonly base = computed(() => `/${(this.auth.panel() ?? 'Admin').toLowerCase()}`);
  readonly backLink = computed(() =>
    this.isEdit() ? [this.base(), 'projects', this.projectId()] : [this.base(), 'projects'],
  );

  // The same rules the API applies. The API's answer is the final word.
  readonly form = this.fb.group(
    {
      projectCode: ['', [Validators.required, Validators.pattern(PROJECT_CODE_PATTERN)]],
      projectName: ['', [Validators.required, Validators.maxLength(200)]],
      clientId: [0, [Validators.min(1)]],
      category: ['', [Validators.required]],
      managerId: [0, [Validators.min(1)]],
      city: ['', [Validators.required, Validators.maxLength(100)]],
      siteAddress: ['', [Validators.required, Validators.maxLength(500)]],
      startDate: ['', [Validators.required]],
      endDate: ['', [Validators.required]],
      approvedBudget: [0, [Validators.required, Validators.min(0), Validators.max(9_999_999_999_999), maxDecimals(2)]],
      description: ['', [Validators.maxLength(2000)]],
    },
    { validators: dateRange },
  );

  async ngOnInit(): Promise<void> {
    try {
      const idParam = this.route.snapshot.paramMap.get('id');
      const [clients, managers] = await Promise.all([
        firstValueFrom(this.lookup.clients()),
        firstValueFrom(this.lookup.managers()),
      ]);

      if (idParam !== null) {
        const id = Number(idParam);
        if (!Number.isInteger(id) || id < 1) throw { status: 404, error: { detail: 'Project not found.' } };
        const p = await firstValueFrom(this.api.get(id));
        this.projectId.set(id);
        this.clients.set(this.ensure(clients, p.clientId, p.clientName));
        this.managers.set(this.ensure(managers, p.managerId, p.managerName));
        this.form.controls.projectCode.disable();
        this.fill(p);
      } else {
        this.clients.set(clients);
        this.managers.set(managers);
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
      const body: ProjectBody = {
        projectName: v.projectName.trim(),
        clientId: v.clientId,
        siteAddress: v.siteAddress.trim(),
        city: v.city.trim(),
        category: v.category,
        managerId: v.managerId,
        startDate: v.startDate,
        endDate: v.endDate,
        approvedBudget: Number(v.approvedBudget),
        description: v.description.trim() || null,
      };

      let saved: ProjectDto;
      if (this.isEdit()) {
        saved = await firstValueFrom(this.api.update(this.projectId()!, { ...body, rowVersion: this.project()!.rowVersion }));
      } else {
        saved = await firstValueFrom(this.api.create({ ...body, projectCode: v.projectCode.trim().toUpperCase() }));
      }

      this.form.markAsPristine();
      this.toast.success(this.isEdit() ? 'Project updated.' : 'Project created.');
      await this.router.navigate([this.base(), 'projects', saved.id]);
    } catch (e) {
      this.handleSaveError(e);
    } finally {
      this.saving.set(false);
    }
  }

  /** Loads the latest version after someone else changed the project. */
  async reload(): Promise<void> {
    const id = this.projectId();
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
      this.banner.set('Someone else changed this project while you were editing.');
      return;
    }
    if (e?.status === 409 && !this.isEdit()) {
      const code = this.form.controls.projectCode;
      code.setErrors({ server: body?.detail ?? 'This project code already exists.' });
      code.markAsTouched();
      this.banner.set(body?.detail ?? 'This project code already exists.');
      return;
    }
    this.banner.set(messageFrom(err));
  }

  private fill(p: ProjectDto): void {
    this.project.set(p);
    this.form.reset({
      projectCode: p.projectCode,
      projectName: p.projectName,
      clientId: p.clientId,
      category: p.category,
      managerId: p.managerId,
      city: p.city,
      siteAddress: p.siteAddress,
      startDate: p.startDate,
      endDate: p.endDate,
      approvedBudget: p.approvedBudget,
      description: p.description ?? '',
    });
  }

  // Keeps the current client or manager visible even if they are no longer in the dropdown list.
  private ensure(list: LookupItem[], id: number, name: string): LookupItem[] {
    return list.some((x) => x.id === id) ? list : [...list, { id, name }];
  }
}