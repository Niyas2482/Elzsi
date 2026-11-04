import { DatePipe } from '@angular/common';
import { Component, computed, inject, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { messageFrom } from '../../../core/services/error-message';
import { ToastService } from '../../../core/services/toast.service';
import { ConfirmDialog } from '../../../shared/components/confirm-dialog/confirm-dialog';
import { ProgressBar } from '../../../shared/components/progress-bar/progress-bar';
import { actionLabel, TASK_STATUS_LABEL } from '../task.constants';
import { TaskDto, TaskStatus } from '../task.models';
import { TaskBadge } from '../task-badge/task-badge';
import { TaskListState } from '../task-list-state';
import { TasksApi } from '../tasks.api';

@Component({
  selector: 'app-task-detail-page',
  imports: [RouterLink, DatePipe, ConfirmDialog, ProgressBar, TaskBadge],
  templateUrl: './task-detail-page.html',
  styleUrl: './task-detail-page.scss',
})
export class TaskDetailPage {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly api = inject(TasksApi);
  private readonly auth = inject(AuthService);
  private readonly toast = inject(ToastService);
  readonly listState = inject(TaskListState);

  private readonly dialog = viewChild.required(ConfirmDialog);

  readonly task = signal<TaskDto | null>(null);
  readonly subTasks = signal<TaskDto[]>([]);
  readonly loading = signal(true);
  readonly error = signal('');
  readonly busy = signal(false);
  readonly tab = signal<'overview' | 'subtasks'>('overview');
  readonly progressValue = signal(0);

  readonly base = computed(() => `/${(this.auth.panel() ?? 'Admin').toLowerCase()}`);
  readonly isMain = computed(() => this.task()?.parentTaskId == null);
  readonly statusLabel = (s: TaskStatus) => TASK_STATUS_LABEL[s];
  readonly actionLabel = actionLabel;

  private id = 0;

  constructor() {
    // The same page shows a main task and its sub-tasks, so reload whenever the id in the URL changes.
    this.route.paramMap.pipe(takeUntilDestroyed()).subscribe((p) => void this.load(Number(p.get('id'))));
  }

  private async load(id: number): Promise<void> {
    this.loading.set(true);
    this.error.set('');
    this.tab.set('overview');

    if (!Number.isInteger(id) || id < 1) {
      this.error.set('Task not found.');
      this.loading.set(false);
      return;
    }
    this.id = id;

    try {
      await this.refresh();
    } catch (e) {
      this.task.set(null);
      this.error.set(messageFrom(e));
    } finally {
      this.loading.set(false);
    }
  }

  /** Reloads the task, and its sub-tasks when it is a main task. */
  private async refresh(): Promise<void> {
    const t = await firstValueFrom(this.api.get(this.id));
    this.task.set(t);
    this.progressValue.set(t.progressPercent);
    this.subTasks.set(t.parentTaskId == null ? await firstValueFrom(this.api.subTasks(this.id)) : []);
  }

  // ---- status ----
  async changeStatus(next: TaskStatus): Promise<void> {
    const t = this.task();
    if (!t || this.busy()) return;

    const label = actionLabel(t.status, next);
    const messages: Partial<Record<TaskStatus, string>> = {
      Completed: 'This task will be marked as completed and can no longer be changed.',
      UnderReview: 'The task will be sent for review.',
      InProgress: t.status === 'UnderReview' ? 'The task will be returned for more work.' : 'The task will be marked as in progress.',
      ToDo: 'The task will go back to To do.',
    };
    const ok = await this.dialog().ask({
      title: `${label}?`,
      message: messages[next] ?? '',
      confirmLabel: label,
      danger: next === 'Completed',
    });
    if (!ok) return;

    await this.run(async () => {
      await firstValueFrom(this.api.changeStatus(t.id, next));
      this.toast.success(`Status changed to ${TASK_STATUS_LABEL[next]}.`);
    });
  }

  // ---- progress ----
  onProgress(e: Event): void {
    this.progressValue.set(Number((e.target as HTMLInputElement).value));
  }

  async saveProgress(): Promise<void> {
    const t = this.task();
    const value = this.progressValue();
    if (!t || this.busy()) return;
    if (!Number.isInteger(value) || value < 0 || value > 100) {
      this.toast.error('Enter a whole number from 0 to 100.');
      return;
    }
    await this.run(async () => {
      await firstValueFrom(this.api.updateProgress(t.id, value));
      this.toast.success('Progress updated.');
    });
  }

  async saveSubProgress(s: TaskDto, input: HTMLInputElement): Promise<void> {
    const value = Number(input.value);
    if (this.busy()) return;
    if (input.value === '' || !Number.isInteger(value) || value < 0 || value > 100) {
      this.toast.error('Enter a whole number from 0 to 100.');
      return;
    }
    await this.run(async () => {
      await firstValueFrom(this.api.updateProgress(s.id, value));
      this.toast.success(`Progress of "${s.title}" updated.`);
    });
  }

  // ---- remove ----
  async remove(): Promise<void> {
    const t = this.task();
    if (!t || this.busy()) return;

    const ok = await this.dialog().ask({
      title: 'Remove this task?',
      message: t.subTaskCount > 0
        ? `This also removes its ${t.subTaskCount} sub-task(s). The history is kept in the audit log.`
        : 'The task will be hidden from lists. The history is kept in the audit log.',
      confirmLabel: 'Remove task',
      danger: true,
    });
    if (!ok) return;

    this.busy.set(true);
    try {
      await firstValueFrom(this.api.remove(t.id));
      this.toast.success('Task removed.');
      await this.router.navigate(
        t.parentTaskId ? [this.base(), 'tasks', t.parentTaskId] : [this.base(), 'tasks'],
        t.parentTaskId ? {} : { queryParams: this.listState.params },
      );
    } catch (e) {
      this.toast.error(messageFrom(e));
    } finally {
      this.busy.set(false);
    }
  }

  /** Runs an action, then reloads. On a failure it shows the message and reloads too. */
  private async run(action: () => Promise<void>): Promise<void> {
    this.busy.set(true);
    try {
      await action();
    } catch (e) {
      this.toast.error(messageFrom(e));
    } finally {
      try {
        await this.refresh();                     // someone else may have changed it
      } catch (e) {
        this.error.set(messageFrom(e));
      }
      this.busy.set(false);
    }
  }
}