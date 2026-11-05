import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { AbstractControl, NonNullableFormBuilder, ReactiveFormsModule, ValidatorFn, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { HasUnsavedChanges } from '../../../core/guards/unsaved-changes.guard';
import { formatDate } from '../../../core/services/date-utils';
import { messageFrom } from '../../../core/services/error-message';
import { ToastService } from '../../../core/services/toast.service';
import { applyServerErrors, errorText } from '../../../shared/validators/form-errors';
import { ProjectDto } from '../../projects/project.models';
import { ProjectsApi } from '../../projects/projects.api';
import { TASK_PRIORITIES, TASK_PRIORITY_LABEL } from '../task.constants';
import { AssigneeOptions, TaskBody, TaskDto, TaskPriority } from '../task.models';
import { TasksApi } from '../tasks.api';

const EMPTY_OPTIONS: AssigneeOptions = { managers: [], workers: [], employees: [] };

// Due date cannot be earlier than the start date (ISO dates compare correctly as text).
const dateRange: ValidatorFn = (group: AbstractControl) => {
  const start = group.get('startDate')?.value as string;
  const due = group.get('dueDate')?.value as string;
  return start && due && due < start ? { dateRange: true } : null;
};

const LABELS: Record<string, string> = {
  title: 'Title', description: 'Description', priority: 'Priority', projectId: 'Project',
  startDate: 'Start date', dueDate: 'Due date', assignee: 'Assignee',
};

@Component({
  selector: 'app-task-form-page',
  imports: [ReactiveFormsModule, RouterLink],
  templateUrl: './task-form-page.html',
  styleUrl: './task-form-page.scss',
})
export class TaskFormPage implements OnInit, HasUnsavedChanges {
  private readonly fb = inject(NonNullableFormBuilder);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly api = inject(TasksApi);
  private readonly projectsApi = inject(ProjectsApi);
  private readonly auth = inject(AuthService);
  private readonly toast = inject(ToastService);

  readonly priorities = TASK_PRIORITIES;
  readonly priorityLabel = (p: TaskPriority) => TASK_PRIORITY_LABEL[p];

  readonly projects = signal<ProjectDto[]>([]);
  readonly options = signal<AssigneeOptions>(EMPTY_OPTIONS);
  readonly task = signal<TaskDto | null>(null);
  readonly parent = signal<TaskDto | null>(null);
  readonly taskId = signal<number | null>(null);
  readonly parentDue = signal<string | null>(null);

  readonly loading = signal(true);
  readonly loadFailed = signal(false);
  readonly saving = signal(false);
  readonly banner = signal('');
  readonly conflict = signal(false);

  readonly isEdit = computed(() => this.taskId() !== null);
  readonly isSub = computed(() => (this.isEdit() ? this.task()?.parentTaskId != null : this.parent() !== null));
  readonly readOnly = computed(() => this.isEdit() && !(this.task()?.canEdit ?? false));
  readonly base = computed(() => `/${(this.auth.panel() ?? 'Admin').toLowerCase()}`);
  readonly backLink = computed(() =>
    this.isEdit() ? [this.base(), 'tasks', this.taskId()]
    : this.parent() ? [this.base(), 'tasks', this.parent()!.id]
    : [this.base(), 'tasks'],
  );
  readonly heading = computed(() =>
    this.isEdit() ? 'Edit task' : this.isSub() ? 'New sub-task' : 'New task',
  );
  readonly parentDueText = computed(() => (this.parentDue() ? formatDate(this.parentDue()!) : ''));

  // A sub-task cannot be due after its main task.
  private readonly dueWithinParent: ValidatorFn = (group: AbstractControl) => {
    const max = this.parentDue();
    const due = group.get('dueDate')?.value as string;
    return max && due && due > max ? { dueWithinParent: true } : null;
  };

  // The same rules the API applies. The API's answer is the final word.
  readonly form = this.fb.group(
    {
      title: ['', [Validators.required, Validators.maxLength(200)]],
      description: ['', [Validators.maxLength(2000)]],
      priority: ['Medium' as TaskPriority, [Validators.required]],
      projectId: [0],
      startDate: [''],
      dueDate: ['', [Validators.required]],
      assignee: [''],            // '' or 'U:<user id>' or 'W:<worker id>'
    },
    { validators: [dateRange, this.dueWithinParent] },
  );

  async ngOnInit(): Promise<void> {
    try {
      const idParam = this.route.snapshot.paramMap.get('id');
      const qp = this.route.snapshot.queryParamMap;

      const projectPage = await firstValueFrom(this.projectsApi.list({ pageSize: 100 }));
      this.projects.set(projectPage.items.filter((p) => p.status !== 'Completed'));

      if (idParam !== null) {
        // ---- edit ----
        const id = Number(idParam);
        if (!Number.isInteger(id) || id < 1) throw { status: 404, error: { detail: 'Task not found.' } };
        const t = await firstValueFrom(this.api.get(id));
        this.taskId.set(id);
        this.task.set(t);
        if (t.parentTaskId) {
          const p = await firstValueFrom(this.api.get(t.parentTaskId));
          this.parent.set(p);
          this.parentDue.set(p.dueDate);
        }
        await this.loadOptions(t.projectId);
        this.keepCurrentAssignee(t);
        this.form.controls.projectId.disable();
        this.fill(t);
      } else if (qp.has('parentTaskId')) {
        // ---- new sub-task ----
        const parentId = Number(qp.get('parentTaskId'));
        if (!Number.isInteger(parentId) || parentId < 1) throw { status: 404, error: { detail: 'Main task not found.' } };
        const p = await firstValueFrom(this.api.get(parentId));
        if (!p.canAddSubTask) throw { status: 422, error: { detail: 'Sub-tasks cannot be added to this task right now.' } };
        this.parent.set(p);
        this.parentDue.set(p.dueDate);
        this.form.controls.projectId.setValue(p.projectId);
        this.form.controls.projectId.disable();
        this.form.controls.dueDate.setValue(p.dueDate);
        await this.loadOptions(p.projectId);
      } else {
        // ---- new main task ----
        if (!this.auth.hasPermission('tasks.assign')) {
          throw { status: 403, error: { detail: 'Only an admin can create a main task. Open a task to add a sub-task.' } };
        }
        const pid = Number(qp.get('projectId'));
        if (pid && this.projects().some((p) => p.id === pid)) {
          this.form.controls.projectId.setValue(pid);
          await this.loadOptions(pid);
        }
      }

      this.applyMode();
    } catch (e) {
      this.banner.set(messageFrom(e));
      this.loadFailed.set(true);
    } finally {
      this.loading.set(false);
    }
  }

  /** A main task must have a manager. A sub-task may be left unassigned. */
  private applyMode(): void {
    const ctl = this.form.controls.assignee;
    if (this.isSub()) ctl.removeValidators(Validators.required);
    else ctl.addValidators(Validators.required);
    ctl.updateValueAndValidity();
    this.form.controls.projectId.setValidators(this.isEdit() || this.isSub() ? [] : [Validators.min(1)]);
    this.form.controls.projectId.updateValueAndValidity();
    this.form.updateValueAndValidity();
  }

  async onProjectChange(): Promise<void> {
    this.form.controls.assignee.setValue('');
    await this.loadOptions(this.form.controls.projectId.value);
  }

  private async loadOptions(projectId: number): Promise<void> {
    if (!projectId) {
      this.options.set(EMPTY_OPTIONS);
      return;
    }
    try {
      this.options.set(await firstValueFrom(this.api.options(projectId)));
    } catch (e) {
      this.options.set(EMPTY_OPTIONS);
      this.banner.set(messageFrom(e));
    }
  }

  // Keeps the current assignee visible even if they are no longer in the list.
  private keepCurrentAssignee(t: TaskDto): void {
    const o = this.options();
    if (t.assigneeUserId) {
      const list = t.parentTaskId ? o.employees : o.managers;
      if (!list.some((x) => x.id === t.assigneeUserId)) {
        const add = { id: t.assigneeUserId, name: t.assigneeName ?? 'Current assignee', detail: null };
        this.options.set(t.parentTaskId
          ? { ...o, employees: [...o.employees, add] }
          : { ...o, managers: [...o.managers, add] });
      }
    } else if (t.assigneeWorkerId && !o.workers.some((x) => x.id === t.assigneeWorkerId)) {
      const add = { id: t.assigneeWorkerId, name: t.assigneeName ?? 'Current worker', detail: t.assigneeDetail };
      this.options.set({ ...o, workers: [...o.workers, add] });
    }
  }

  err(name: string): string | null {
    const control = this.form.get(name);
    const overrides: Record<string, Record<string, string>> = {
      projectId: { min: 'Select a project.' },
      dueDate: { required: 'Due date is required.' },
      assignee: { required: 'Select the manager for this task.' },
    };
    const own = errorText(control, LABELS[name], overrides[name]);
    if (own) return own;

    if (name === 'dueDate' && (control?.touched || control?.dirty)) {
      if (this.form.hasError('dateRange')) return 'Due date cannot be earlier than the start date.';
      if (this.form.hasError('dueWithinParent')) {
        return `Due date cannot be after the main task's due date (${this.parentDueText()}).`;
      }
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
      const body: TaskBody = {
        title: v.title.trim(),
        description: v.description.trim() || null,
        priority: v.priority,
        startDate: v.startDate || null,
        dueDate: v.dueDate,
        assigneeUserId: v.assignee.startsWith('U:') ? Number(v.assignee.slice(2)) : null,
        assigneeWorkerId: v.assignee.startsWith('W:') ? Number(v.assignee.slice(2)) : null,
      };

      let saved: TaskDto;
      if (this.isEdit()) {
        saved = await firstValueFrom(this.api.update(this.taskId()!, { ...body, rowVersion: this.task()!.rowVersion }));
      } else {
        saved = await firstValueFrom(this.api.create({
          ...body,
          projectId: v.projectId,
          parentTaskId: this.parent()?.id ?? null,
        }));
      }

      this.form.markAsPristine();
      this.toast.success(this.isEdit() ? 'Task updated.' : 'Task created.');
      await this.router.navigate([this.base(), 'tasks', saved.id]);
    } catch (e) {
      this.handleSaveError(e);
    } finally {
      this.saving.set(false);
    }
  }

  /** Loads the latest version after someone else changed the task. */
  async reload(): Promise<void> {
    const id = this.taskId();
    if (id === null) return;
    try {
      const t = await firstValueFrom(this.api.get(id));
      this.task.set(t);
      this.fill(t);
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
      this.banner.set('Someone else changed this task while you were editing.');
      return;
    }
    this.banner.set(messageFrom(err));
  }

  private fill(t: TaskDto): void {
    this.form.reset({
      title: t.title,
      description: t.description ?? '',
      priority: t.priority,
      projectId: t.projectId,
      startDate: t.startDate ?? '',
      dueDate: t.dueDate,
      assignee: t.assigneeUserId ? `U:${t.assigneeUserId}` : t.assigneeWorkerId ? `W:${t.assigneeWorkerId}` : '',
    });
  }
}