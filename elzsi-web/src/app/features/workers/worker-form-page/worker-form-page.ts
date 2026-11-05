import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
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
import { TradeDto } from '../../trades/trade.models';
import { TradesApi } from '../../trades/trades.api';
import { WAGE_LABEL, WAGE_TYPES, WORKER_PHONE_PATTERN } from '../worker.constants';
import { WageType, WorkerBody, WorkerDto } from '../worker.models';
import { WorkersApi } from '../workers.api';

const LABELS: Record<string, string> = {
  fullName: 'Name', phone: 'Phone', tradeId: 'Trade', wageType: 'Wage type',
  wageRate: 'Wage rate', joiningDate: 'Joining date', projectId: 'Project',
};

const OVERRIDES: Record<string, Record<string, string>> = {
  tradeId: { min: 'Select a trade.' },
  projectId: { min: 'Select the project this worker will work on.' },
  joiningDate: { required: 'Joining date is required.' },
  wageRate: { min: 'Wage rate cannot be negative.', required: 'Wage rate is required.' },
  phone: { pattern: 'Phone must be 7 to 15 digits, optionally starting with +.' },
};

@Component({
  selector: 'app-worker-form-page',
  imports: [ReactiveFormsModule, RouterLink],
  templateUrl: './worker-form-page.html',
  styleUrl: './worker-form-page.scss',
})
export class WorkerFormPage implements OnInit, HasUnsavedChanges {
  private readonly fb = inject(NonNullableFormBuilder);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly api = inject(WorkersApi);
  private readonly tradesApi = inject(TradesApi);
  private readonly projectsApi = inject(ProjectsApi);
  private readonly auth = inject(AuthService);
  private readonly toast = inject(ToastService);

  readonly wageTypes = WAGE_TYPES;
  readonly wageLabel = (t: WageType) => WAGE_LABEL[t];

  readonly trades = signal<TradeDto[]>([]);
  readonly projects = signal<ProjectDto[]>([]);
  readonly worker = signal<WorkerDto | null>(null);
  readonly workerId = signal<number | null>(null);

  readonly loading = signal(true);
  readonly loadFailed = signal(false);
  readonly saving = signal(false);
  readonly banner = signal('');
  readonly conflict = signal(false);

  readonly isEdit = computed(() => this.workerId() !== null);
  readonly isAdmin = computed(() => this.auth.session()?.roles.includes('Admin') ?? false);
  readonly readOnly = computed(() => this.worker()?.status === 'Left');
  readonly base = computed(() => `/${(this.auth.panel() ?? 'Admin').toLowerCase()}`);
  readonly backLink = computed(() =>
    this.isEdit() ? [this.base(), 'workers', this.workerId()] : [this.base(), 'workers'],
  );

  // The same rules the API applies. The API's answer is the final word.
  readonly form = this.fb.group({
    fullName: ['', [Validators.required, Validators.maxLength(150)]],
    phone: ['', [Validators.maxLength(20), Validators.pattern(WORKER_PHONE_PATTERN)]],
    tradeId: [0, [Validators.min(1)]],
    wageType: ['Daily' as WageType, [Validators.required]],
    wageRate: [0, [Validators.required, Validators.min(0), Validators.max(10_000_000), maxDecimals(2)]],
    joiningDate: [todayIst(), [Validators.required]],
    projectId: [0],
  });

  async ngOnInit(): Promise<void> {
    try {
      const idParam = this.route.snapshot.paramMap.get('id');
      const [trades, projectPage] = await Promise.all([
        firstValueFrom(this.tradesApi.list(false)),
        firstValueFrom(this.projectsApi.list({ pageSize: 100 })),
      ]);
      this.projects.set(projectPage.items.filter((p) => p.status !== 'Completed'));

      if (idParam !== null) {
        const id = Number(idParam);
        if (!Number.isInteger(id) || id < 1) throw { status: 404, error: { detail: 'Worker not found.' } };
        const w = await firstValueFrom(this.api.get(id));
        this.workerId.set(id);
        // Keep the worker's current trade visible even if it was switched off later.
        this.trades.set(trades.some((t) => t.id === w.tradeId)
          ? trades
          : [...trades, { id: w.tradeId, name: w.tradeName, isActive: false, workerCount: 0 }]);
        this.form.controls.projectId.disable();
        this.fill(w);
      } else {
        this.trades.set(trades);
        // A manager must choose one of his own projects. An admin can leave it empty.
        if (!this.isAdmin()) {
          this.form.controls.projectId.addValidators(Validators.min(1));
          this.form.controls.projectId.updateValueAndValidity();
        }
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
      const body: WorkerBody = {
        fullName: v.fullName.trim(),
        phone: v.phone.trim() || null,
        tradeId: v.tradeId,
        wageType: v.wageType,
        wageRate: Number(v.wageRate),
        joiningDate: v.joiningDate,
      };

      let saved: WorkerDto;
      if (this.isEdit()) {
        saved = await firstValueFrom(this.api.update(this.workerId()!, { ...body, rowVersion: this.worker()!.rowVersion }));
      } else {
        saved = await firstValueFrom(this.api.create({ ...body, projectId: v.projectId || null }));
      }

      this.form.markAsPristine();
      this.toast.success(this.isEdit() ? 'Worker updated.' : `Worker ${saved.workerCode} created.`);
      await this.router.navigate([this.base(), 'workers', saved.id]);
    } catch (e) {
      this.handleSaveError(e);
    } finally {
      this.saving.set(false);
    }
  }

  /** Loads the latest version after someone else changed the worker. */
  async reload(): Promise<void> {
    const id = this.workerId();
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
      this.banner.set('Someone else changed this worker while you were editing.');
      return;
    }
    this.banner.set(messageFrom(err));
  }

  private fill(w: WorkerDto): void {
    this.worker.set(w);
    this.form.reset({
      fullName: w.fullName,
      phone: w.phone ?? '',
      tradeId: w.tradeId,
      wageType: w.wageType,
      wageRate: w.wageRate,
      joiningDate: w.joiningDate,
      projectId: 0,
    });
  }
}