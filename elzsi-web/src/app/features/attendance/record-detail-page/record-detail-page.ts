import { HttpErrorResponse } from '@angular/common/http';
import { DatePipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { AbstractControl, NonNullableFormBuilder, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { messageFrom } from '../../../core/services/error-message';
import { ToastService } from '../../../core/services/toast.service';
import { applyServerErrors, errorText } from '../../../shared/validators/form-errors';
import { AttendanceApi } from '../attendance.api';
import {
  ATTENDANCE_LABEL, ATTENDANCE_STATUSES, defaultsFor, describeEntry, needsHours, validateEntry,
} from '../attendance.constants';
import { AttendanceDto, AttendanceStatus, CorrectionDto } from '../attendance.models';
import { AttendanceBadge } from '../attendance-badge/attendance-badge';
import { AttendanceTabs } from '../attendance-tabs/attendance-tabs';

// The hours must make sense for the chosen status (the same rules as the API).
function entryRule(group: AbstractControl): ValidationErrors | null {
  const v = (group as { getRawValue: () => { status: AttendanceStatus; hoursWorked: number | null; overtimeHours: number } }).getRawValue();
  const message = validateEntry(v.status, v.hoursWorked, v.overtimeHours);
  return message ? { entry: message } : null;
}

@Component({
  selector: 'app-record-detail-page',
  imports: [RouterLink, DatePipe, ReactiveFormsModule, AttendanceBadge, AttendanceTabs],
  templateUrl: './record-detail-page.html',
  styleUrl: './record-detail-page.scss',
})
export class RecordDetailPage {
  private readonly fb = inject(NonNullableFormBuilder);
  private readonly route = inject(ActivatedRoute);
  private readonly api = inject(AttendanceApi);
  private readonly auth = inject(AuthService);
  private readonly toast = inject(ToastService);

  readonly statuses = ATTENDANCE_STATUSES;
  readonly statusLabel = (s: AttendanceStatus) => ATTENDANCE_LABEL[s];
  readonly describe = describeEntry;

  readonly record = signal<AttendanceDto | null>(null);
  readonly history = signal<CorrectionDto[]>([]);
  readonly loading = signal(true);
  readonly error = signal('');
  readonly saving = signal(false);
  readonly banner = signal('');
  readonly conflict = signal(false);

  readonly base = computed(() => `/${(this.auth.panel() ?? 'Admin').toLowerCase()}`);

  readonly form = this.fb.group(
    {
      status: ['Present' as AttendanceStatus, [Validators.required]],
      hoursWorked: [null as number | null],
      overtimeHours: [0],
      remarks: ['', [Validators.maxLength(500)]],
      reason: ['', [Validators.required, Validators.minLength(5), Validators.maxLength(500)]],
    },
    { validators: [entryRule] },
  );

  private id = 0;

  constructor() {
    // Choosing another status fills in sensible hours and switches the fields on or off.
    this.form.controls.status.valueChanges.pipe(takeUntilDestroyed()).subscribe((s) => {
      const d = defaultsFor(s);
      this.form.controls.hoursWorked.setValue(d.hours);
      this.form.controls.overtimeHours.setValue(d.overtime);
      this.applyEnabled(s);
    });

    // The same page can show another record when the id changes, so reload on every change.
    this.route.paramMap.pipe(takeUntilDestroyed()).subscribe((p) => void this.load(Number(p.get('id'))));
  }

  private applyEnabled(s: AttendanceStatus): void {
    const hours = this.form.controls.hoursWorked;
    const overtime = this.form.controls.overtimeHours;
    if (needsHours(s)) hours.enable({ emitEvent: false }); else hours.disable({ emitEvent: false });
    if (s === 'Overtime') overtime.enable({ emitEvent: false }); else overtime.disable({ emitEvent: false });
  }

  private async load(id: number): Promise<void> {
    this.loading.set(true);
    this.error.set('');
    this.banner.set('');
    this.conflict.set(false);

    if (!Number.isInteger(id) || id < 1) {
      this.error.set('Attendance record not found.');
      this.loading.set(false);
      return;
    }
    this.id = id;

    try {
      await this.refresh();
    } catch (e) {
      this.record.set(null);
      this.error.set(messageFrom(e));
    } finally {
      this.loading.set(false);
    }
  }

  private async refresh(): Promise<void> {
    const [rec, hist] = await Promise.all([firstValueFrom(this.api.get(this.id)), firstValueFrom(this.api.corrections(this.id))]);
    this.record.set(rec);
    this.history.set(hist);
    this.fill(rec);
  }

  private fill(r: AttendanceDto): void {
    // No events here: the status listener would overwrite the loaded hours with the defaults.
    this.form.reset(
      { status: r.status, hoursWorked: r.hoursWorked, overtimeHours: r.overtimeHours, remarks: r.remarks ?? '', reason: '' },
      { emitEvent: false },
    );
    this.applyEnabled(r.status);
    this.form.updateValueAndValidity();
  }

  err(name: string): string | null {
    return errorText(this.form.get(name), name === 'reason' ? 'Reason' : 'Remarks', {
      required: 'A reason is required. It is kept in the history.',
      minlength: 'Give a reason of at least 5 characters.',
    });
  }

  entryError(): string | null {
    const c = this.form.controls;
    return this.form.hasError('entry') && (c.hoursWorked.touched || c.overtimeHours.touched || c.status.touched || c.reason.touched)
      ? (this.form.errors?.['entry'] as string)
      : null;
  }

  private unchanged(r: AttendanceDto): boolean {
    const v = this.form.getRawValue();
    const hours = needsHours(v.status) ? v.hoursWorked : null;
    const overtime = v.status === 'Overtime' ? v.overtimeHours : 0;
    return r.status === v.status && (r.hoursWorked ?? null) === hours &&
      r.overtimeHours === overtime && (r.remarks ?? '') === v.remarks.trim();
  }

  async save(): Promise<void> {
    const r = this.record();
    if (!r || !r.canCorrect || this.saving()) return;               // stops double submits

    this.banner.set('');
    this.conflict.set(false);
    this.form.markAllAsTouched();
    if (this.form.invalid) {
      this.banner.set('Please fix the highlighted fields.');
      return;
    }
    if (this.unchanged(r)) {
      this.banner.set('Nothing changed. Change at least one value before saving.');
      return;
    }

    this.saving.set(true);
    try {
      const v = this.form.getRawValue();
      await firstValueFrom(this.api.correct(r.id, {
        status: v.status,
        hoursWorked: needsHours(v.status) ? v.hoursWorked : null,
        overtimeHours: v.status === 'Overtime' ? v.overtimeHours : 0,
        remarks: v.remarks.trim() || null,
        reason: v.reason.trim(),
        rowVersion: r.rowVersion,
      }));
      this.toast.success('Attendance corrected. The old values are kept in the history.');
      await this.refresh();
    } catch (e) {
      this.handleSaveError(e);
    } finally {
      this.saving.set(false);
    }
  }

  /** Loads the latest version after someone else changed the record. */
  async reload(): Promise<void> {
    try {
      await this.refresh();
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
      this.banner.set('Someone else changed this record while you were editing.');
      return;
    }
    this.banner.set(messageFrom(err));
  }
}