import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, OnInit, computed, inject, signal, viewChild } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { todayIst } from '../../../core/services/date-utils';
import { messageFrom } from '../../../core/services/error-message';
import { ToastService } from '../../../core/services/toast.service';
import { ConfirmDialog } from '../../../shared/components/confirm-dialog/confirm-dialog';
import { ProjectDto } from '../../projects/project.models';
import { ProjectsApi } from '../../projects/projects.api';
import { WAGE_LABEL, WAGE_UNIT } from '../worker.constants';
import { AssignmentDto, WorkerDto, WorkerStatus } from '../worker.models';
import { WorkerListState } from '../worker-list-state';
import { WorkerStatusBadge } from '../worker-status-badge/worker-status-badge';
import { WorkersApi } from '../workers.api';

interface StatusAction {
  status: WorkerStatus;
  label: string;
}

@Component({
  selector: 'app-worker-detail-page',
  imports: [RouterLink, DatePipe, CurrencyPipe, WorkerStatusBadge, ConfirmDialog],
  templateUrl: './worker-detail-page.html',
  styleUrl: './worker-detail-page.scss',
})
export class WorkerDetailPage implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly api = inject(WorkersApi);
  private readonly projectsApi = inject(ProjectsApi);
  private readonly auth = inject(AuthService);
  private readonly toast = inject(ToastService);
  readonly listState = inject(WorkerListState);

  private readonly dialog = viewChild.required(ConfirmDialog);

  readonly worker = signal<WorkerDto | null>(null);
  readonly assignments = signal<AssignmentDto[]>([]);
  private readonly projectChoices = signal<ProjectDto[]>([]);

  readonly loading = signal(true);
  readonly error = signal('');
  readonly busy = signal(false);
  readonly tab = signal<'overview' | 'assignments'>('overview');
  readonly leavingOpen = signal(false);
  readonly leavingDate = signal(todayIst());
  readonly today = todayIst();

  readonly base = computed(() => `/${(this.auth.panel() ?? 'Admin').toLowerCase()}`);
  readonly wageLabel = computed(() => (this.worker() ? WAGE_LABEL[this.worker()!.wageType] : ''));
  readonly wageUnit = computed(() => (this.worker() ? WAGE_UNIT[this.worker()!.wageType] : ''));

  readonly canWrite = computed(() => this.auth.hasPermission('workers.write'));
  readonly isLeft = computed(() => this.worker()?.status === 'Left');
  readonly canEdit = computed(() => this.canWrite() && !this.isLeft());

  readonly statusActions = computed<StatusAction[]>(() => {
    const w = this.worker();
    if (!w || !this.canWrite()) return [];
    if (w.status === 'Active') return [{ status: 'OnLeave', label: 'Mark as on leave' }];
    if (w.status === 'OnLeave') return [{ status: 'Active', label: 'Mark as active' }];
    return [];
  });

  // Projects the worker can still be added to (not completed, not already current).
  readonly availableProjects = computed(() =>
    this.projectChoices().filter(
      (p) => p.status !== 'Completed' && !this.assignments().some((a) => a.isCurrent && a.projectId === p.id),
    ),
  );

  private id = 0;

  async ngOnInit(): Promise<void> {
    const id = Number(this.route.snapshot.paramMap.get('id'));
    if (!Number.isInteger(id) || id < 1) {
      this.error.set('Worker not found.');
      this.loading.set(false);
      return;
    }
    this.id = id;

    try {
      const [w, a] = await Promise.all([firstValueFrom(this.api.get(id)), firstValueFrom(this.api.assignments(id))]);
      this.worker.set(w);
      this.assignments.set(a);
    } catch (e) {
      this.error.set(messageFrom(e));
      return;
    } finally {
      this.loading.set(false);
    }

    // The project list only matters for people who can add assignments. A failure must not block the page.
    if (this.canWrite()) {
      try {
        this.projectChoices.set((await firstValueFrom(this.projectsApi.list({ pageSize: 100 }))).items);
      } catch { /* the "add to project" box simply stays empty */ }
    }
  }

  // ---- status ----
  async changeStatus(action: StatusAction): Promise<void> {
    if (this.busy()) return;
    const ok = await this.dialog().ask({
      title: action.label + '?',
      message: `The worker will be marked as ${action.status === 'OnLeave' ? 'on leave' : 'active'}.`,
      confirmLabel: 'Confirm',
    });
    if (!ok) return;
    await this.sendStatus(action.status, null);
  }

  openLeaving(): void {
    this.leavingDate.set(todayIst());
    this.leavingOpen.set(true);
  }

  onLeavingDate(e: Event): void {
    this.leavingDate.set((e.target as HTMLInputElement).value);
  }

  async confirmLeft(): Promise<void> {
    const w = this.worker();
    if (!w || this.busy()) return;
    if (!this.leavingDate()) {
      this.toast.error('Choose the leaving date.');
      return;
    }
    const ok = await this.dialog().ask({
      title: 'Mark as left?',
      message: 'All of this worker\'s open project assignments will end on the leaving date. This cannot be undone.',
      confirmLabel: 'Mark as left',
      danger: true,
    });
    if (!ok) return;
    await this.sendStatus('Left', this.leavingDate());
  }

  private async sendStatus(status: WorkerStatus, leaving: string | null): Promise<void> {
    this.busy.set(true);
    try {
      this.worker.set(await firstValueFrom(this.api.changeStatus(this.id, status, leaving)));
      this.assignments.set(await firstValueFrom(this.api.assignments(this.id)));
      this.leavingOpen.set(false);
      this.toast.success('Status updated.');
    } catch (e) {
      this.toast.error(messageFrom(e));
      await this.refresh();                               // someone else may have changed it
    } finally {
      this.busy.set(false);
    }
  }

  // ---- assignments ----
  async addAssignment(project: HTMLSelectElement, from: HTMLInputElement, to: HTMLInputElement): Promise<void> {
    const projectId = Number(project.value);
    if (!projectId) {
      this.toast.error('Select a project first.');
      return;
    }
    if (!from.value) {
      this.toast.error('Choose the start date.');
      return;
    }
    if (to.value && to.value < from.value) {
      this.toast.error('End date cannot be earlier than the start date.');
      return;
    }
    if (this.busy()) return;

    this.busy.set(true);
    try {
      await firstValueFrom(this.api.addAssignment(this.id, projectId, from.value, to.value || null));
      project.value = '0';
      to.value = '';
      await this.refresh();
      this.toast.success('Worker assigned to the project.');
    } catch (e) {
      this.toast.error(messageFrom(e));
    } finally {
      this.busy.set(false);
    }
  }

  async endAssignment(a: AssignmentDto): Promise<void> {
    if (this.busy()) return;
    const toDate = a.fromDate > this.today ? a.fromDate : this.today;   // never before the start date
    const ok = await this.dialog().ask({
      title: 'End this assignment?',
      message: `${this.worker()?.fullName} will leave ${a.projectCode} on ${toDate}. The history is kept.`,
      confirmLabel: 'End assignment',
      danger: true,
    });
    if (!ok) return;

    this.busy.set(true);
    try {
      await firstValueFrom(this.api.endAssignment(this.id, a.id, toDate));
      await this.refresh();
      this.toast.success('Assignment ended.');
    } catch (e) {
      this.toast.error(messageFrom(e));
    } finally {
      this.busy.set(false);
    }
  }

  private async refresh(): Promise<void> {
    try {
      const [w, a] = await Promise.all([firstValueFrom(this.api.get(this.id)), firstValueFrom(this.api.assignments(this.id))]);
      this.worker.set(w);
      this.assignments.set(a);
    } catch (e) {
      // A manager loses sight of a worker once the worker is no longer on his projects.
      this.error.set(messageFrom(e));
    }
  }
}